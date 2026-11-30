using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// BlueImpact > UI > Configurar panel de Skills (video)
// Crea el bloque de video en Checkpoint_Skill_Menu_UI y reacomoda NAME y Descripcion
// en la columna derecha. Todo se puede deshacer con Ctrl+Z.
public static class SkillPanelSetup
{
    // Zonas en coordenadas normalizadas del objeto "Bg" (0,0 = abajo izquierda, 1,1 = arriba derecha).
    // Si algo queda corrido, ajusta estos valores y vuelve a ejecutar.
    // Orden de arriba a abajo: Nombre -> Video -> Descripcion (termina encima del cuadro de ayuda).
    private static readonly Vector2 NameMin  = new Vector2(0.70f, 0.875f);
    private static readonly Vector2 NameMax  = new Vector2(0.95f, 0.94f);
    private static readonly Vector2 VideoMin = new Vector2(0.70f, 0.63f);
    private static readonly Vector2 VideoMax = new Vector2(0.95f, 0.865f);
    private static readonly Vector2 DescMin  = new Vector2(0.70f, 0.35f);
    private static readonly Vector2 DescMax  = new Vector2(0.95f, 0.615f);

    private const string VideoRootName = "SkillVideoRoot";

    [MenuItem("BlueImpact/UI/Configurar panel de Skills (video)")]
    private static void Setup()
    {
        SkillManagementPanel panel = Resources.FindObjectsOfTypeAll<SkillManagementPanel>()
            .FirstOrDefault(p => p.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(p));

        if (panel == null)
        {
            EditorUtility.DisplayDialog("Panel de Skills",
                "No encontré SkillManagementPanel en la escena abierta. Abre Persistent_Scene.", "OK");
            return;
        }

        var so = new SerializedObject(panel);
        var nameText = so.FindProperty("skillNameText").objectReferenceValue as TMP_Text;
        var infoText = so.FindProperty("skillInfoText").objectReferenceValue as TMP_Text;

        if (nameText == null || infoText == null)
        {
            EditorUtility.DisplayDialog("Panel de Skills",
                "Asigna Skill Name Text y Skill Info Text en el SkillManagementPanel primero.", "OK");
            return;
        }

        RectTransform reference = panel.GetComponentsInChildren<RectTransform>(true)
            .FirstOrDefault(t => t.name == "Bg") ?? (RectTransform)panel.transform;

        var parent = (RectTransform)nameText.rectTransform.parent;
        Undo.SetCurrentGroupName("Configurar panel de Skills");
        int group = Undo.GetCurrentGroup();

        // Quitar un bloque anterior si ya se ejecutó antes.
        var old = parent.Find(VideoRootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        // ---------- Contenedor ----------
        var root = NewUI(VideoRootName, parent);
        Place(root, reference, VideoMin, VideoMax);
        var frame = Undo.AddComponent<Image>(root.gameObject);
        frame.color = new Color(0.24f, 0.17f, 0.35f, 1f);   // borde morado, como el marco del panel
        frame.raycastTarget = false;
        // El marco toma la proporcion del video (16:9): sin franjas negras.
        var rootFitter = Undo.AddComponent<AspectRatioFitter>(root.gameObject);
        rootFitter.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        rootFitter.aspectRatio = 16f / 9f;

        // ---------- Pantalla del video (16:9 dentro del marco) ----------
        var screenRT = NewUI("VideoScreen", root);
        Stretch(screenRT, 5f);
        var screen = Undo.AddComponent<RawImage>(screenRT.gameObject);
        screen.raycastTarget = false;
        var fitter = Undo.AddComponent<AspectRatioFitter>(screenRT.gameObject);
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;

        // ---------- Icono grande (si la skill no tiene video) ----------
        var iconRT = NewUI("DetailIcon", root);
        Stretch(iconRT, 16f);
        var icon = Undo.AddComponent<Image>(iconRT.gameObject);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        iconRT.gameObject.SetActive(false);

        // ---------- VideoPlayer ----------
        var player = Undo.AddComponent<VideoPlayer>(root.gameObject);
        player.playOnAwake = false;
        player.isLooping = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.skipOnDrop = true;

        root.gameObject.SetActive(false);   // el panel lo muestra al elegir una skill

        // ---------- Textos ----------
        Undo.RecordObject(nameText.rectTransform, "Mover NAME");
        Undo.RecordObject(nameText, "Ajustar NAME");
        Place(nameText.rectTransform, reference, NameMin, NameMax);
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 18;
        nameText.fontSizeMax = Mathf.Max(24, nameText.fontSize);
        nameText.alignment = TextAlignmentOptions.MidlineLeft;

        Undo.RecordObject(infoText.rectTransform, "Mover Descripcion");
        Undo.RecordObject(infoText, "Ajustar Descripcion");
        Place(infoText.rectTransform, reference, DescMin, DescMax);
        infoText.enableAutoSizing = false;
        infoText.fontSize = 24;
        infoText.lineSpacing = 8;
        infoText.paragraphSpacing = 6;
        infoText.alignment = TextAlignmentOptions.TopLeft;
        infoText.overflowMode = TextOverflowModes.Ellipsis;   // si no cabe, termina en "..."

        // ---------- Asignar referencias ----------
        so.FindProperty("videoRoot").objectReferenceValue = root.gameObject;
        so.FindProperty("videoScreen").objectReferenceValue = screen;
        so.FindProperty("videoPlayer").objectReferenceValue = player;
        so.FindProperty("detailIcon").objectReferenceValue = icon;
        so.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[SkillPanelSetup] Panel de Skills configurado. Guarda la escena.", panel);
    }

    private static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Crear " + name);
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt, float padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

    // Coloca rt sobre la zona normalizada [min,max] del rect de reference, sin cambiar su padre.
    private static void Place(RectTransform rt, RectTransform reference, Vector2 min, Vector2 max)
    {
        Rect r = reference.rect;
        Vector3 w0 = reference.TransformPoint(new Vector3(r.xMin + min.x * r.width, r.yMin + min.y * r.height, 0f));
        Vector3 w1 = reference.TransformPoint(new Vector3(r.xMin + max.x * r.width, r.yMin + max.y * r.height, 0f));

        var parent = (RectTransform)rt.parent;
        Vector2 l0 = parent.InverseTransformPoint(w0);
        Vector2 l1 = parent.InverseTransformPoint(w1);

        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;
        rt.sizeDelta = new Vector2(Mathf.Abs(l1.x - l0.x), Mathf.Abs(l1.y - l0.y));
        rt.anchoredPosition = (l0 + l1) * 0.5f - parent.rect.center;
    }
}
