using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UI;

/// <summary>
/// Esquema de controles: dibujo del teclado+mouse o del mando, con una etiqueta
/// por acción y una línea que señala la tecla/botón que la activa.
/// - Cada etiqueta es un KeybindButton: clic (o A con el mando) para reasignar.
/// - Si se reasigna una tecla, la línea se mueve a la nueva.
/// - Sub-pestañas PC (teclado y mouse) / Xbox / PlayStation. Las de mando comparten
///   los mismos bindings; cambia el dibujo y los nombres (A / Cruz, LB / L1...).
/// Lo crea la herramienta BlueImpact → UI → Crear esquema de controles.
/// </summary>
public class ControlsSchematic : MonoBehaviour
{
    public struct Bind
    {
        public string label, action;
        public int binding;
        public Bind(string label, string action, int binding) { this.label = label; this.action = action; this.binding = binding; }
    }

    [Header("Dibujos")]
    [SerializeField] private Image diagram;
    [SerializeField] private Sprite keyboardMouseSprite;
    [SerializeField] private Sprite xboxSprite;
    [SerializeField] private Sprite playStationSprite;

    [Header("Etiquetas")]
    [Tooltip("Plantilla desactivada que se copia para cada acción.")]
    [SerializeField] private KeybindButton calloutTemplate;
    [SerializeField] private RectTransform calloutsRoot;
    [SerializeField] private RectTransform linesRoot;
    [SerializeField] private Vector2 calloutSize = new Vector2(250f, 40f);
    [SerializeField] private float edgePadding = 8f;
    [SerializeField] private float maxSpacing = 62f;

    [Header("Líneas")]
    [SerializeField] private Color lineColor = new Color32(0x1F, 0x1C, 0x3B, 0xFF);
    [SerializeField] private float lineWidth = 3f;
    [SerializeField] private float dotSize = 12f;
    [SerializeField] private Color dotColor = new Color32(0x7A, 0x74, 0xE0, 0xFF);

    [Header("Sub-pestañas")]
    [SerializeField] private Button keyboardTab;
    [SerializeField] private Button xboxTab;
    [SerializeField] private Button playStationTab;
    [SerializeField] private Color activeTabColor = Color.white;
    [SerializeField] private Color inactiveTabColor = new Color(1f, 1f, 1f, 0.45f);

    [Header("Ajustes por dispositivo")]
    [Tooltip("Se muestran solo en Teclado y mouse (sensibilidad del mouse, invertir ratón...).")]
    [SerializeField] private GameObject[] keyboardOnly;
    [Tooltip("Se muestran solo con mando, Xbox o PlayStation (sensibilidad del mando...).")]
    [SerializeField] private GameObject[] gamepadOnly;

    private Bind[] keyboardBinds = new Bind[0];
    private Bind[] gamepadBinds = new Bind[0];
    private ControlScheme scheme;
    private bool dirty;

    private readonly List<KeybindButton> callouts = new List<KeybindButton>();
    private readonly List<GameObject> lineObjects = new List<GameObject>();
    private string lastBindingSignature;

    public ControlScheme Scheme => scheme;
    private bool IsGamepad => scheme != ControlScheme.KeyboardMouse;

    private void Awake()
    {
        if (keyboardTab != null) keyboardTab.onClick.AddListener(() => SetScheme(ControlScheme.KeyboardMouse));
        if (xboxTab != null) xboxTab.onClick.AddListener(() => SetScheme(ControlScheme.Xbox));
        if (playStationTab != null) playStationTab.onClick.AddListener(() => SetScheme(ControlScheme.PlayStation));
        if (calloutTemplate != null) calloutTemplate.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        KeybindButton.BindingsChanged += MarkDirty;
        dirty = true;
    }

    private void OnDisable()
    {
        KeybindButton.BindingsChanged -= MarkDirty;
    }

    // Si cambia el tamaño del panel (resolución), recolocar.
    private void OnRectTransformDimensionsChange() => dirty = true;

    public void MarkDirty() => dirty = true;

    /// <summary>Llamado por MenuSettingsUI al abrir los ajustes.</summary>
    public void Setup(Bind[] keyboard, Bind[] gamepad)
    {
        keyboardBinds = keyboard ?? new Bind[0];
        gamepadBinds = gamepad ?? new Bind[0];
        SetScheme(DetectScheme());
    }

    /// <summary>
    /// Elige la pestaña según el último dispositivo usado y el tipo de mando conectado.
    /// </summary>
    public static ControlScheme DetectScheme()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return ControlScheme.KeyboardMouse;

        // Solo el teclado: el cursor del mando mueve el ratón y falsearía la comparación.
        double padTime = pad.lastUpdateTime;
        double kbTime = Keyboard.current != null ? Keyboard.current.lastUpdateTime : 0;

        if (kbTime > padTime) return ControlScheme.KeyboardMouse;
        return pad is DualShockGamepad ? ControlScheme.PlayStation : ControlScheme.Xbox;
    }

    public void SetScheme(ControlScheme newScheme)
    {
        scheme = newScheme;
        bool gamepad = IsGamepad;

        if (diagram != null)
        {
            diagram.sprite = scheme == ControlScheme.Xbox ? xboxSprite
                           : scheme == ControlScheme.PlayStation ? playStationSprite
                           : keyboardMouseSprite;
            diagram.preserveAspect = true;
            diagram.enabled = diagram.sprite != null;
        }

        if (keyboardOnly != null) foreach (GameObject go in keyboardOnly) if (go != null) go.SetActive(!gamepad);
        if (gamepadOnly != null) foreach (GameObject go in gamepadOnly) if (go != null) go.SetActive(gamepad);

        SetTabVisual(keyboardTab, scheme == ControlScheme.KeyboardMouse);
        SetTabVisual(xboxTab, scheme == ControlScheme.Xbox);
        SetTabVisual(playStationTab, scheme == ControlScheme.PlayStation);

        RebuildCallouts();
        dirty = true;
    }

    // En PlayStation, si la acción tiene un binding propio de PS (ej. panel táctil), se usa ese.
    private int ResolveBinding(Bind b)
    {
        if (scheme == ControlScheme.PlayStation && InputRebindingManager.Instance != null)
        {
            int ps = InputRebindingManager.Instance.FindBindingIndex(b.action, "<DualShockGamepad>");
            if (ps >= 0) return ps;
        }
        return b.binding;
    }

    private void SetTabVisual(Button tab, bool active)
    {
        if (tab == null || tab.targetGraphic == null) return;
        tab.targetGraphic.color = active ? activeTabColor : inactiveTabColor;
        tab.transform.localScale = active ? Vector3.one : Vector3.one * 0.92f;
    }

    // ---------- Etiquetas ----------

    private void RebuildCallouts()
    {
        foreach (KeybindButton c in callouts) if (c != null) Destroy(c.gameObject);
        callouts.Clear();

        if (calloutTemplate == null || calloutsRoot == null) return;

        foreach (Bind b in IsGamepad ? gamepadBinds : keyboardBinds)
        {
            KeybindButton c = Instantiate(calloutTemplate, calloutsRoot);
            c.gameObject.name = "Callout_" + b.label;
            c.gameObject.SetActive(true);
            c.SetScheme(scheme);
            c.Initialize(b.label, b.action, ResolveBinding(b));
            callouts.Add(c);
        }
    }

    // Refresca textos tras "Reiniciar controles".
    public void RefreshAll()
    {
        foreach (KeybindButton c in callouts) if (c != null) c.RefreshDisplay();
        dirty = true;
    }

    private void LateUpdate()
    {
        // Detecta reasignaciones aunque no vengan de un KeybindButton.
        string signature = BuildSignature();
        if (signature != lastBindingSignature)
        {
            lastBindingSignature = signature;
            dirty = true;
        }

        if (!dirty) return;
        dirty = false;
        Layout();
    }

    private string BuildSignature()
    {
        var mgr = InputRebindingManager.Instance;
        if (mgr == null) return "";

        var sb = new System.Text.StringBuilder();
        foreach (Bind b in IsGamepad ? gamepadBinds : keyboardBinds)
            sb.Append(mgr.GetBindingPath(b.action, ResolveBinding(b))).Append('|');
        sb.Append(scheme);
        return sb.ToString();
    }

    // ---------- Distribución ----------

    private struct Item
    {
        public KeybindButton callout;
        public bool hasAnchor;
        public Vector2 anchor; // en coordenadas locales de calloutsRoot
        public bool left;
    }

    private void Layout()
    {
        ClearLines();
        if (calloutsRoot == null || callouts.Count == 0) return;

        Canvas.ForceUpdateCanvases();

        Rect area = calloutsRoot.rect;
        var binds = IsGamepad ? gamepadBinds : keyboardBinds;
        var mgr = InputRebindingManager.Instance;

        var items = new List<Item>();
        for (int i = 0; i < callouts.Count && i < binds.Length; i++)
        {
            var item = new Item { callout = callouts[i] };

            string path = mgr != null ? mgr.GetBindingPath(binds[i].action, ResolveBinding(binds[i])) : "";
            if (ControlsSchematicLayout.TryGetPosition(path, scheme, out Vector2 n) && TryDiagramToLocal(n, out Vector2 local))
            {
                item.hasAnchor = true;
                item.anchor = local;
                item.left = n.x < 0.5f;
            }
            items.Add(item);
        }

        // Equilibrar columnas: mover a la otra columna los más cercanos al centro.
        BalanceColumns(items, area);

        PlaceColumn(items, true, area);
        PlaceColumn(items, false, area);
    }

    private void BalanceColumns(List<Item> items, Rect area)
    {
        // Sin anclaje: a la columna con menos etiquetas.
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].hasAnchor) continue;
            Item it = items[i];
            it.left = Count(items, true) <= Count(items, false);
            items[i] = it;
        }

        float centerX = area.center.x;
        while (Mathf.Abs(Count(items, true) - Count(items, false)) > 1)
        {
            bool fromLeft = Count(items, true) > Count(items, false);
            int best = -1;
            float bestDist = float.MaxValue;

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].left != fromLeft) continue;
                float d = items[i].hasAnchor ? Mathf.Abs(items[i].anchor.x - centerX) : 0f;
                if (d < bestDist) { bestDist = d; best = i; }
            }

            if (best < 0) break;
            Item it = items[best];
            it.left = !fromLeft;
            items[best] = it;
        }
    }

    private static int Count(List<Item> items, bool left)
    {
        int c = 0;
        foreach (Item i in items) if (i.left == left) c++;
        return c;
    }

    private void PlaceColumn(List<Item> all, bool left, Rect area)
    {
        var column = all.FindAll(i => i.left == left);
        if (column.Count == 0) return;

        // De arriba a abajo según la altura de su tecla, para que las líneas no se crucen.
        column.Sort((a, b) =>
        {
            float ya = a.hasAnchor ? a.anchor.y : area.yMin;
            float yb = b.hasAnchor ? b.anchor.y : area.yMin;
            return yb.CompareTo(ya);
        });

        float usable = area.height - edgePadding * 2f;
        float spacing = Mathf.Min(maxSpacing, usable / column.Count);
        float blockHeight = spacing * column.Count;
        float top = area.center.y + blockHeight * 0.5f;

        float x = left
            ? area.xMin + edgePadding + calloutSize.x * 0.5f
            : area.xMax - edgePadding - calloutSize.x * 0.5f;

        for (int i = 0; i < column.Count; i++)
        {
            Item it = column[i];
            var rt = (RectTransform)it.callout.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = calloutSize;

            Vector2 pos = new Vector2(x, top - spacing * (i + 0.5f));
            rt.localPosition = pos;

            if (!it.hasAnchor) continue;

            // Línea: tramo horizontal corto desde la etiqueta y luego directo a la tecla.
            float edgeX = left ? pos.x + calloutSize.x * 0.5f : pos.x - calloutSize.x * 0.5f;
            Vector2 start = new Vector2(edgeX, pos.y);
            Vector2 elbow = new Vector2(edgeX + (left ? 18f : -18f), pos.y);

            AddLine(start, elbow);
            AddLine(elbow, it.anchor);
            AddDot(it.anchor);
        }
    }

    // Posición normalizada del dibujo (origen arriba-izquierda) → local de calloutsRoot.
    private bool TryDiagramToLocal(Vector2 normalized, out Vector2 local)
    {
        local = default;
        if (diagram == null || diagram.sprite == null) return false;

        RectTransform drt = diagram.rectTransform;
        Rect r = drt.rect;

        // Rect real del sprite dentro de la imagen (Preserve Aspect).
        float spriteAspect = diagram.sprite.rect.width / diagram.sprite.rect.height;
        float w = r.width, h = r.height;
        if (w / h > spriteAspect) w = h * spriteAspect; else h = w / spriteAspect;
        float x0 = r.center.x - w * 0.5f;
        float y1 = r.center.y + h * 0.5f;

        Vector3 inDiagram = new Vector3(x0 + normalized.x * w, y1 - normalized.y * h, 0f);
        Vector3 world = drt.TransformPoint(inDiagram);
        local = calloutsRoot.InverseTransformPoint(world);
        return true;
    }

    // ---------- Líneas ----------

    private RectTransform LinesParent => linesRoot != null ? linesRoot : calloutsRoot;

    private void AddLine(Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float length = d.magnitude;
        if (length < 0.5f) return;

        var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(LinesParent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = new Vector2(length, lineWidth);
        rt.localPosition = ToLinesSpace(a);
        rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);

        var img = go.GetComponent<Image>();
        img.color = lineColor;
        img.raycastTarget = false;

        lineObjects.Add(go);
    }

    private void AddDot(Vector2 p)
    {
        var go = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(LinesParent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(dotSize, dotSize);
        rt.localPosition = ToLinesSpace(p);
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f); // rombo

        var img = go.GetComponent<Image>();
        img.color = dotColor;
        img.raycastTarget = false;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = lineColor;
        outline.effectDistance = new Vector2(1.5f, 1.5f);

        lineObjects.Add(go);
    }

    // Las líneas pueden vivir en otro contenedor (detrás de las etiquetas).
    private Vector3 ToLinesSpace(Vector2 calloutLocal)
    {
        if (LinesParent == calloutsRoot) return calloutLocal;
        return LinesParent.InverseTransformPoint(calloutsRoot.TransformPoint(calloutLocal));
    }

    private void ClearLines()
    {
        foreach (GameObject go in lineObjects) if (go != null) Destroy(go);
        lineObjects.Clear();
    }
}
