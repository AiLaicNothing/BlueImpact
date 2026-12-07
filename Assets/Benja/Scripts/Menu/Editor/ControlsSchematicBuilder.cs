#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Crea el esquema de controles (PC / Xbox / PlayStation) dentro de la pestaña Controles.
/// Uso: selecciona el objeto que contiene la pestaña Controles (el que tiene la lista de
/// teclas y la columna de sensibilidad) y usa
/// BlueImpact → UI → Crear esquema de controles.
/// - Oculta la lista con scroll.
/// - Mueve sensibilidad / invertir / reiniciar a una fila abajo.
/// - Asigna todo en MenuSettingsUI. Se puede deshacer con Ctrl+Z.
/// </summary>
public static class ControlsSchematicBuilder
{
    private const string MenuPath = "BlueImpact/UI/Crear esquema de controles";
    private const string SpriteFolder = "Assets/Benja/Textures/UI/Controls/";

    private const float TabsHeight = 52f;
    private const float BottomHeight = 74f;
    private static readonly Vector2 CalloutSize = new Vector2(250f, 40f);

    [MenuItem(MenuPath)]
    private static void Build()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null || !(selected.transform is RectTransform))
        {
            EditorUtility.DisplayDialog("Esquema de controles",
                "Selecciona en la jerarquía el objeto de la pestaña CONTROLES (el que contiene la lista de teclas y los sliders de sensibilidad).", "OK");
            return;
        }

        MenuSettingsUI menu = selected.GetComponentInParent<MenuSettingsUI>(true);
        if (menu == null)
        {
            EditorUtility.DisplayDialog("Esquema de controles", "No encontré un MenuSettingsUI en los padres del objeto seleccionado.", "OK");
            return;
        }

        Sprite kbmSprite = ImportSprite("SchematicKeyboardMouse.png");
        Sprite xboxSprite = ImportSprite("SchematicXbox.png");
        Sprite psSprite = ImportSprite("SchematicPlayStation.png");

        Undo.SetCurrentGroupName("Crear esquema de controles");
        int undoGroup = Undo.GetCurrentGroup();

        var menuSO = new SerializedObject(menu);
        var root = (RectTransform)selected.transform;

        // La raíz correcta es la pestaña que contiene la lista con scroll (ControlsTabContent).
        // Si se seleccionó la lista o algo dentro de ella, subir hasta ahí.
        var listContainer = menuSO.FindProperty("keybindsContainer").objectReferenceValue as Transform;
        if (listContainer != null)
        {
            ScrollRect listScroll = listContainer.GetComponentInParent<ScrollRect>(true);
            Transform listRoot = listScroll != null ? listScroll.transform : listContainer;
            if (listRoot.parent is RectTransform tabRoot && root != tabRoot)
            {
                Debug.Log($"[ControlsSchematicBuilder] Usando '{tabRoot.name}' como pestaña (seleccionaste '{root.name}').", tabRoot);
                root = tabRoot;
            }
        }

        // Dentro de una instancia de prefab en la escena, Unity no deja mover sus hijos
        // (la fila de abajo quedaría vacía). Hay que hacerlo en Prefab Mode.
        if (PrefabUtility.IsPartOfPrefabInstance(root))
        {
            EditorUtility.DisplayDialog("Esquema de controles",
                "Este panel es una instancia de prefab en la escena, y Unity no deja mover sus filas desde aquí.\n\n" +
                "Abre el prefab (doble clic en MenuSettingsPanel en Project), selecciona ControlsTabContent y vuelve a usar esta opción.", "OK");
            return;
        }

        if (root.GetComponentInChildren<ControlsSchematic>(true) != null)
        {
            EditorUtility.DisplayDialog("Esquema de controles",
                $"'{root.name}' ya tiene un esquema. Deshaz (Ctrl+Z) o borra el anterior antes de crear otro.", "OK");
            return;
        }

        // ---------- Estilo tomado del prefab de teclas ----------
        var prefab = menuSO.FindProperty("keybindButtonPrefab").objectReferenceValue as KeybindButton;
        Sprite frameSprite = null, keySprite = null;
        TMP_FontAsset font = null;
        Color textColor = new Color32(0x1F, 0x1C, 0x3B, 0xFF);
        if (prefab != null)
        {
            var pso = new SerializedObject(prefab);
            var keyBtn = pso.FindProperty("button").objectReferenceValue as Button;
            var label = pso.FindProperty("labelText").objectReferenceValue as TextMeshProUGUI;
            if (keyBtn != null && keyBtn.targetGraphic is Image ki) keySprite = ki.sprite;
            if (label != null)
            {
                font = label.font;
                textColor = label.color;
                Image li = label.GetComponentInParent<Image>();
                if (li != null) frameSprite = li.sprite;
            }
        }

        // ---------- Ocultar la lista con scroll ----------
        var container = menuSO.FindProperty("keybindsContainer").objectReferenceValue as Transform;
        if (container != null)
        {
            ScrollRect sr = container.GetComponentInParent<ScrollRect>(true);
            GameObject oldList = sr != null ? sr.gameObject : container.gameObject;
            Undo.RecordObject(oldList, "Ocultar lista");
            oldList.SetActive(false);
        }

        // ---------- Sub-pestañas ----------
        RectTransform tabs = CreateRect("SchemeTabs", root);
        SetStretchTop(tabs, TabsHeight, 6f);
        var tabsLayout = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
        tabsLayout.childAlignment = TextAnchor.MiddleCenter;
        tabsLayout.spacing = 24f;
        tabsLayout.childControlWidth = tabsLayout.childControlHeight = false;
        tabsLayout.childForceExpandWidth = tabsLayout.childForceExpandHeight = false;

        Button pcTab = CreateTab(tabs, "PC", "TECLADO Y MOUSE", keySprite, font);
        Button xboxTab = CreateTab(tabs, "Xbox", "XBOX", keySprite, font);
        Button psTab = CreateTab(tabs, "PlayStation", "PLAYSTATION", keySprite, font);

        // ---------- Zona del esquema ----------
        RectTransform area = CreateRect("ControlsSchematic", root);
        Stretch(area);
        area.offsetMax = new Vector2(-8f, -(TabsHeight + 10f));
        area.offsetMin = new Vector2(8f, BottomHeight + 8f);

        RectTransform diagramRT = CreateRect("Diagram", area);
        Stretch(diagramRT);
        float side = CalloutSize.x + 40f;
        diagramRT.offsetMin = new Vector2(side, 10f);
        diagramRT.offsetMax = new Vector2(-side, -10f);
        var diagram = diagramRT.gameObject.AddComponent<Image>();
        diagram.sprite = kbmSprite;
        diagram.preserveAspect = true;
        diagram.raycastTarget = false;

        RectTransform lines = CreateRect("Lines", area);
        Stretch(lines);
        RectTransform callouts = CreateRect("Callouts", area);
        Stretch(callouts);

        KeybindButton template = CreateCalloutTemplate(callouts, frameSprite, keySprite, font, textColor);

        // ---------- Fila de abajo ----------
        RectTransform bottom = CreateRect("BottomRow", root);
        SetStretchBottom(bottom, BottomHeight, 4f);
        var bottomLayout = bottom.gameObject.AddComponent<HorizontalLayoutGroup>();
        bottomLayout.childAlignment = TextAnchor.MiddleCenter;
        bottomLayout.spacing = 16f;
        bottomLayout.childControlWidth = bottomLayout.childControlHeight = false;
        bottomLayout.childForceExpandWidth = bottomLayout.childForceExpandHeight = false;
        bottomLayout.childScaleWidth = bottomLayout.childScaleHeight = true;

        var keyboardOnly = new List<GameObject>();
        var gamepadOnly = new List<GameObject>();

        // Cada ajuste se mueve con su fila completa (el hijo directo de la pestaña que lo contiene).
        var resetBtn = menuSO.FindProperty("resetKeybindsButton").objectReferenceValue as Button;
        var mouseRow = menuSO.FindProperty("mouseSensitivitySlider").objectReferenceValue as SettingSlider;
        var padRow = menuSO.FindProperty("gamepadSensitivitySlider").objectReferenceValue as SettingSlider;

        Transform resetRow = resetBtn != null ? RowOf(resetBtn.transform, root) : null;
        Transform mouseT = mouseRow != null ? RowOf(mouseRow.transform, root) : null;
        Transform padT = padRow != null ? RowOf(padRow.transform, root) : null;

        var toggleRows = new List<Transform>();
        foreach (SettingToggle t in root.GetComponentsInChildren<SettingToggle>(true))
        {
            Transform row = RowOf(t.transform, root);
            if (row != null && row != resetRow && row != mouseT && row != padT && !toggleRows.Contains(row))
                toggleRows.Add(row);
        }

        // Escala común: que quepan en una fila las que se ven a la vez en PC
        // (sensibilidad + toggles + reiniciar).
        int pcVisible = (mouseT != null ? 1 : 0) + toggleRows.Count + (resetRow != null ? 1 : 0);
        float rowW = 600f, rowH = 80f;
        if (mouseT is RectTransform mrt) { rowW = mrt.rect.width; rowH = mrt.rect.height; }
        float widthFit = pcVisible > 0 ? (root.rect.width - 24f - bottomLayout.spacing * (pcVisible - 1)) / (pcVisible * rowW) : 1f;
        rowScale = Mathf.Min(1f, (BottomHeight - 6f) / rowH, widthFit);

        if (mouseT != null) { MoveToBottom(mouseT, bottom); keyboardOnly.Add(mouseT.gameObject); }
        if (padT != null) { MoveToBottom(padT, bottom); gamepadOnly.Add(padT.gameObject); }

        // Toggles de esta pestaña (por ejemplo "Invertir ratón") → solo PC.
        foreach (Transform row in toggleRows)
        {
            MoveToBottom(row, bottom);
            keyboardOnly.Add(row.gameObject);
        }

        if (resetRow != null) MoveToBottom(resetRow, bottom);

        // ---------- Componente y referencias ----------
        var schematic = Undo.AddComponent<ControlsSchematic>(area.gameObject);
        var so = new SerializedObject(schematic);
        so.FindProperty("diagram").objectReferenceValue = diagram;
        so.FindProperty("keyboardMouseSprite").objectReferenceValue = kbmSprite;
        so.FindProperty("xboxSprite").objectReferenceValue = xboxSprite;
        so.FindProperty("playStationSprite").objectReferenceValue = psSprite;
        so.FindProperty("calloutTemplate").objectReferenceValue = template;
        so.FindProperty("calloutsRoot").objectReferenceValue = callouts;
        so.FindProperty("linesRoot").objectReferenceValue = lines;
        so.FindProperty("calloutSize").vector2Value = CalloutSize;
        so.FindProperty("keyboardTab").objectReferenceValue = pcTab;
        so.FindProperty("xboxTab").objectReferenceValue = xboxTab;
        so.FindProperty("playStationTab").objectReferenceValue = psTab;
        SetArray(so.FindProperty("keyboardOnly"), keyboardOnly);
        SetArray(so.FindProperty("gamepadOnly"), gamepadOnly);
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.RecordObject(menu, "Asignar esquema");
        menuSO.Update();
        menuSO.FindProperty("controlsSchematic").objectReferenceValue = schematic;
        menuSO.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = area.gameObject;
        Debug.Log("[ControlsSchematicBuilder] Esquema creado. Ajusta tamaños en ControlsSchematic y BottomRow si hace falta.", area);
    }

    [MenuItem(MenuPath, true)]
    private static bool Validate() =>
        Selection.activeGameObject != null && Selection.activeGameObject.GetComponentInParent<MenuSettingsUI>(true) != null;

    // ---------- Helpers ----------

    private static Sprite ImportSprite(string file)
    {
        string path = SpriteFolder + file;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[ControlsSchematicBuilder] No encontré {path}");
            return null;
        }

        if (importer.textureType != TextureImporterType.Sprite || importer.maxTextureSize < 4096)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Crear " + name);
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
    }

    private static void SetStretchTop(RectTransform rt, float height, float margin)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, height);
        rt.anchoredPosition = new Vector2(0f, -margin);
    }

    private static void SetStretchBottom(RectTransform rt, float height, float margin)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(0f, height);
        rt.anchoredPosition = new Vector2(0f, margin);
    }

    // Hijo directo de 'root' que contiene a 't' (la fila completa).
    private static Transform RowOf(Transform t, Transform root)
    {
        if (t == null || !t.IsChildOf(root) || t == root) return null;
        while (t.parent != null && t.parent != root) t = t.parent;
        return t.parent == root ? t : null;
    }

    private static float rowScale = 1f;

    private static void MoveToBottom(Transform t, RectTransform bottom)
    {
        var rt = t as RectTransform;
        Vector2 size = rt != null ? rt.rect.size : Vector2.zero;

        Undo.SetTransformParent(t, bottom, "Mover a la fila de abajo");
        Undo.RecordObject(t, "Escalar fila");

        if (rt != null)
        {
            // Tamaño fijo (por si tenía anchors estirados) y escala para que quepan en una fila.
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.localScale = new Vector3(rowScale, rowScale, 1f);
        }
    }

    private static Button CreateTab(Transform parent, string name, string text, Sprite sprite, TMP_FontAsset font)
    {
        RectTransform rt = CreateRect("Tab_" + name, parent);
        rt.sizeDelta = new Vector2(text.Length > 8 ? 240f : 170f, TabsHeight - 6f);

        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;

        RectTransform trt = CreateRect("Text", rt);
        Stretch(trt);
        var tmp = trt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 12f;
        tmp.fontSizeMax = 24f;
        tmp.color = Color.white;
        tmp.raycastTarget = false;

        if (rt.gameObject.GetComponent<UIButtonSound>() == null) rt.gameObject.AddComponent<UIButtonSound>();
        return btn;
    }

    // Etiqueta compacta:  [ SALTAR      | ESPACIO ]
    private static KeybindButton CreateCalloutTemplate(Transform parent, Sprite frame, Sprite key, TMP_FontAsset font, Color textColor)
    {
        RectTransform rt = CreateRect("CalloutTemplate", parent);
        rt.sizeDelta = CalloutSize;

        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = frame;
        bg.type = frame != null && frame.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;

        // Etiqueta (izquierda, 56%)
        RectTransform lrt = CreateRect("Label", rt);
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(0.56f, 1f);
        lrt.offsetMin = new Vector2(8f, 2f);
        lrt.offsetMax = new Vector2(-4f, -2f);
        var label = lrt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = "ACCIÓN";
        label.color = textColor;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableAutoSizing = true;
        label.fontSizeMin = 10f;
        label.fontSizeMax = 18f;
        label.raycastTarget = false;

        // Tecla (derecha, botón para reasignar)
        RectTransform krt = CreateRect("Key", rt);
        krt.anchorMin = new Vector2(0.56f, 0f);
        krt.anchorMax = new Vector2(1f, 1f);
        krt.offsetMin = new Vector2(2f, 3f);
        krt.offsetMax = new Vector2(-3f, -3f);
        var kimg = krt.gameObject.AddComponent<Image>();
        kimg.sprite = key;
        kimg.type = key != null && key.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        // El botón va en toda la etiqueta: clic en cualquier parte para reasignar.
        var kbtn = rt.gameObject.AddComponent<Button>();
        kbtn.targetGraphic = kimg;
        var nav = kbtn.navigation; nav.mode = Navigation.Mode.None; kbtn.navigation = nav;
        rt.gameObject.AddComponent<UIButtonSound>();

        RectTransform ktrt = CreateRect("Text", krt);
        Stretch(ktrt);
        ktrt.offsetMin = new Vector2(6f, 0f);
        ktrt.offsetMax = new Vector2(-6f, 0f);
        var ktext = ktrt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) ktext.font = font;
        ktext.text = "TECLA";
        ktext.color = Color.white;
        ktext.alignment = TextAlignmentOptions.Center;
        ktext.enableAutoSizing = true;
        ktext.fontSizeMin = 9f;
        ktext.fontSizeMax = 17f;
        ktext.raycastTarget = false;

        var kb = rt.gameObject.AddComponent<KeybindButton>();
        var so = new SerializedObject(kb);
        so.FindProperty("button").objectReferenceValue = kbtn;
        so.FindProperty("labelText").objectReferenceValue = label;
        so.FindProperty("keybindText").objectReferenceValue = ktext;
        so.ApplyModifiedPropertiesWithoutUndo();

        rt.gameObject.SetActive(false);
        return kb;
    }

    private static void SetArray(SerializedProperty prop, List<GameObject> items)
    {
        prop.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
#endif
