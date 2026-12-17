using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Pestaña "Mapa" del Journal: una página por zona, cubierta de neblina que se disipa al descubrir checkpoints.
public class MinimapPanel_UI : MonoBehaviour
{
    [Header("Zonas (en orden de páginas)")]
    [SerializeField] private List<MapZoneData> zones = new();

    [Header("Mapa")]
    [SerializeField] private RawImage mapImage;
    [SerializeField] private AspectRatioFitter mapFitter;
    [SerializeField] private RawImage fogImage;
    [SerializeField] private RectTransform iconLayer;

    [Header("Marcadores")]
    [SerializeField] private RectTransform playerMarker;
    [Tooltip("Plantilla inactiva de icono de checkpoint (con un TMP hijo para el nombre).")]
    [SerializeField] private RectTransform checkpointIconTemplate;
    [SerializeField] private bool showCheckpointNames = true;
    [SerializeField] private Color checkpointNameColor = new(0.98f, 0.94f, 0.82f, 1f);
    [SerializeField] private Color checkpointNameOutline = new(0.12f, 0.06f, 0.19f, 1f);
    [SerializeField, Range(0f, 0.5f)] private float checkpointNameOutlineWidth = 0.25f;

    [Header("Textos y botones")]
    [SerializeField] private TextMeshProUGUI zoneTitle;
    [SerializeField] private TextMeshProUGUI pageText;
    [SerializeField] private TextMeshProUGUI emptyMessage;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;

    [Header("Pestañas de piso (niveles por pisos)")]
    [Tooltip("Opcional. Si está vacío se crean solas en la esquina superior izquierda del mapa.")]
    [SerializeField] private RectTransform floorTabs;
    [SerializeField] private float floorTabFontSize = 24f;
    [SerializeField] private Color floorTabColor = new(0.93f, 0.86f, 0.70f, 0.9f);
    [SerializeField] private Color floorTabTextColor = new(0.22f, 0.16f, 0.11f, 1f);
    [SerializeField] private Color floorTabSelectedColor = new(0.12f, 0.06f, 0.19f, 0.95f);
    [SerializeField] private Color floorTabSelectedTextColor = new(0.98f, 0.94f, 0.82f, 1f);

    [Header("Progreso de la zona (hoja derecha)")]
    [SerializeField] private TextMeshProUGUI checkpointsText;
    [SerializeField] private TextMeshProUGUI upgradePointsText;
    [SerializeField] private TextMeshProUGUI skillsText;
    [SerializeField] private TextMeshProUGUI completionText;

    [Header("Zonas sin explorar")]
    [Tooltip("Mostrar también las zonas sin checkpoints descubiertos (todo bajo neblina).")]
    [SerializeField] private bool showUndiscoveredZones = true;
    [SerializeField] private string unknownZoneName = "???";

    [Header("Neblina")]
    [SerializeField] private Color mistColor = new(0.36f, 0.32f, 0.47f, 0.93f);
    [SerializeField] private Color mistHighlight = new(0.66f, 0.62f, 0.76f, 1f);
    [SerializeField, Range(1f, 10f)] private float cloudScale = 4f;
    [Tooltip("Cuánto sobresale la neblina del mapa, para que el borde se funda con la hoja.")]
    [SerializeField, Range(0f, 0.2f)] private float fogOverflow = 0.06f;
    [SerializeField, Range(0.05f, 0.6f)] private float edgeSoftness = 0.3f;
    [SerializeField, Range(0f, 0.4f)] private float edgeNoise = 0.15f;
    [SerializeField, Range(64, 512)] private int fogResolution = 256;
    [Tooltip("Ancho del borde difuminado de las formas libres (metros del mundo).")]
    [SerializeField, Min(0.5f)] private float shapeFeather = 4f;
    [SerializeField] private Color missingMapColor = new(0.93f, 0.86f, 0.70f);

    [Header("Animación al descubrir")]
    [SerializeField, Min(0.1f)] private float revealDuration = 1.8f;
    [SerializeField] private AudioClip revealSound;
    [SerializeField, Range(0f, 1f)] private float revealVolume = 0.8f;

    // Checkpoints descubiertos que todavía no se han visto aparecer en el mapa.
    private static readonly HashSet<string> pendingReveal = new();

    public static void MarkPendingReveal(string checkpointID)
    {
        if (!string.IsNullOrEmpty(checkpointID)) pendingReveal.Add(checkpointID);
    }

    public IReadOnlyList<MapZoneData> Zones => zones;
    public TMP_FontAsset TitleFont => zoneTitle != null ? zoneTitle.font : null;

    // Cada página es una zona; los niveles por pisos juntan sus pisos en la misma página.
    private readonly List<List<MapZoneData>> pages = new();
    private readonly List<int> pageFloor = new();
    private readonly List<(Button button, Image background, TextMeshProUGUI label)> floorButtons = new();
    private readonly List<RectTransform> spawnedIcons = new();
    private readonly List<RectTransform> pendingIcons = new();
    private readonly HashSet<string> discoveredIDs = new();

    private Texture2D fogTexture;
    private Color32[] fogPixels;
    private float[] baseReveal, newReveal, revealOrder, cloud, edgeFade;
    private int page;
    private Coroutine revealRoutine;
    private AudioSource audioSource;

    private void OnEnable()
    {
        if (previousButton != null) previousButton.onClick.AddListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.AddListener(NextPage);

        Refresh(true);
    }

    private void OnDisable()
    {
        if (previousButton != null) previousButton.onClick.RemoveListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.RemoveListener(NextPage);

        if (revealRoutine != null) StopCoroutine(revealRoutine);
        revealRoutine = null;
    }

    private void OnDestroy()
    {
        if (fogTexture != null) Destroy(fogTexture);
    }

    private void Update()
    {
        if (pages.Count == 0) return;

        Gamepad pad = Gamepad.current;
        Keyboard keyboard = Keyboard.current;

        if (pages.Count > 1)
        {
            if ((pad != null && pad.dpad.right.wasPressedThisFrame) || (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame))
                NextPage();
            else if ((pad != null && pad.dpad.left.wasPressedThisFrame) || (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame))
                PreviousPage();
        }

        if (pages[page].Count > 1)
        {
            if ((pad != null && pad.dpad.up.wasPressedThisFrame) || (keyboard != null && keyboard.upArrowKey.wasPressedThisFrame))
                ShowFloor(pageFloor[page] + 1);
            else if ((pad != null && pad.dpad.down.wasPressedThisFrame) || (keyboard != null && keyboard.downArrowKey.wasPressedThisFrame))
                ShowFloor(pageFloor[page] - 1);
        }
    }

    public void NextPage() => ShowPage(page + 1);
    public void PreviousPage() => ShowPage(page - 1);
    public void ShowFloor(int floor)
    {
        if (pages.Count == 0) return;
        pageFloor[page] = Mathf.Clamp(floor, 0, pages[page].Count - 1);
        ShowPage(page);
    }

    public void Refresh(bool goToPlayerZone)
    {
        CollectDiscovered();

        BuildPages();

        bool hasMap = pages.Count > 0;

        if (emptyMessage != null) emptyMessage.gameObject.SetActive(!hasMap);
        if (mapImage != null) mapImage.gameObject.SetActive(hasMap);
        if (zoneTitle != null) zoneTitle.gameObject.SetActive(hasMap);
        if (pageText != null) pageText.gameObject.SetActive(pages.Count > 1);
        if (previousButton != null) previousButton.gameObject.SetActive(pages.Count > 1);
        if (nextButton != null) nextButton.gameObject.SetActive(pages.Count > 1);

        if (!hasMap)
        {
            if (floorTabs != null) floorTabs.gameObject.SetActive(false);
            return;
        }

        int target = page;

        if (goToPlayerZone)
        {
            // Primero la zona con algo nuevo por revelar; si no, donde está el jugador.
            Transform player = GetPlayer();

            if (!FocusOn(HasPendingReveal) && player != null)
                FocusOn(z => z.Contains(player.position));

            target = page;
        }

        ShowPage(target);
    }

    private void ShowPage(int index)
    {
        if (pages.Count == 0) return;

        if (revealRoutine != null) StopCoroutine(revealRoutine);
        revealRoutine = null;

        page = (index % pages.Count + pages.Count) % pages.Count;
        List<MapZoneData> floors = pages[page];
        MapZoneData zone = floors[pageFloor[page]];
        bool known = floors.Exists(HasDiscoveredRegion);

        if (zoneTitle != null)
            zoneTitle.text = known ? PageTitle(floors[0]) : unknownZoneName;
        if (pageText != null) pageText.text = $"{page + 1} / {pages.Count}";

        UpdateFloorTabs(floors);

        if (mapImage != null)
        {
            mapImage.texture = zone.mapTexture;
            mapImage.color = zone.mapTexture != null ? Color.white : missingMapColor;
        }
        if (mapFitter != null) mapFitter.aspectRatio = zone.Aspect;

        bool animate = BuildFog(zone);
        BuildIcons(zone);
        PlacePlayer(zone);
        UpdateProgress(floors, zone);

        if (animate && isActiveAndEnabled) revealRoutine = StartCoroutine(RevealRoutine(zone));
        else ComposeFog(1f);
    }

    // =========================
    // Progreso (checkpoints, puntos de mejora, habilidades)
    // =========================

    // =========================
    // Páginas y pisos
    // =========================

    private void BuildPages()
    {
        var oldFloors = new Dictionary<string, int>();
        for (int i = 0; i < pages.Count; i++) oldFloors[PageKey(pages[i][0])] = pageFloor[i];

        pages.Clear();
        pageFloor.Clear();

        foreach (MapZoneData zone in zones)
        {
            if (zone == null) continue;

            List<MapZoneData> existing = zone.useFloor ? pages.Find(p => p[0].useFloor && p[0].sceneName == zone.sceneName) : null;
            if (existing != null) existing.Add(zone);
            else pages.Add(new List<MapZoneData> { zone });
        }

        pages.RemoveAll(p => !showUndiscoveredZones && !p.Exists(HasDiscoveredRegion));

        foreach (List<MapZoneData> floors in pages)
        {
            floors.Sort((a, b) => a.floorBottom.CompareTo(b.floorBottom));
            pageFloor.Add(oldFloors.TryGetValue(PageKey(floors[0]), out int floor) ? Mathf.Min(floor, floors.Count - 1) : 0);
        }

        if (page >= pages.Count) page = 0;
    }

    private static string PageKey(MapZoneData zone) => zone.useFloor ? "floors:" + zone.sceneName : zone.name;

    private bool FocusOn(System.Predicate<MapZoneData> match)
    {
        for (int p = 0; p < pages.Count; p++)
        {
            int floor = pages[p].FindIndex(match);
            if (floor < 0) continue;

            page = p;
            pageFloor[p] = floor;
            return true;
        }

        return false;
    }

    private static string PageTitle(MapZoneData zone)
    {
        string title = string.IsNullOrEmpty(zone.displayName) ? zone.sceneName : zone.displayName;
        int dash = zone.useFloor ? title.LastIndexOf(" - ", System.StringComparison.Ordinal) : -1;
        return dash > 0 ? title.Substring(0, dash) : title;
    }

    private static string FloorLabel(MapZoneData zone, int index)
    {
        string title = zone.displayName ?? "";
        int dash = title.LastIndexOf(" - ", System.StringComparison.Ordinal);
        return dash > 0 ? title.Substring(dash + 3) : $"Piso {index + 1}";
    }

    private void UpdateFloorTabs(List<MapZoneData> floors)
    {
        bool show = floors.Count > 1;
        if (!show && floorTabs == null) return;

        EnsureFloorTabs();
        floorTabs.gameObject.SetActive(show);
        if (!show) return;

        while (floorButtons.Count < floors.Count) floorButtons.Add(CreateFloorButton());

        // El piso más alto arriba, como en un edificio.
        for (int i = 0; i < floorButtons.Count; i++)
        {
            var (button, background, label) = floorButtons[i];
            int floor = floors.Count - 1 - i;
            bool active = floor >= 0;
            button.gameObject.SetActive(active);
            if (!active) continue;

            bool selected = floor == pageFloor[page];
            label.text = FloorLabel(floors[floor], floor);
            label.color = selected ? floorTabSelectedTextColor : floorTabTextColor;
            background.color = selected ? floorTabSelectedColor : floorTabColor;

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => ShowFloor(floor));
        }
    }

    private void EnsureFloorTabs()
    {
        if (floorTabs != null) return;

        Transform parent = mapImage != null && mapImage.transform.parent != null ? mapImage.transform.parent : transform;
        floorTabs = new GameObject("FloorTabs", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        floorTabs.SetParent(parent, false);
        floorTabs.anchorMin = floorTabs.anchorMax = floorTabs.pivot = new Vector2(0f, 1f);
        floorTabs.anchoredPosition = new Vector2(8f, -8f);

        var layout = floorTabs.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        var fitter = floorTabs.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private (Button, Image, TextMeshProUGUI) CreateFloorButton()
    {
        var go = new GameObject("FloorTab", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(floorTabs, false);

        var element = go.GetComponent<LayoutElement>();
        element.preferredWidth = floorTabFontSize * 6f;
        element.preferredHeight = floorTabFontSize * 1.8f;

        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(go.transform, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        if (TitleFont != null) label.font = TitleFont;
        label.fontSize = floorTabFontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;

        return (go.GetComponent<Button>(), go.GetComponent<Image>(), label);
    }

    // =========================
    // Progreso (de toda la zona, con todos sus pisos)
    // =========================

    private struct Tally
    {
        public int checkpointsFound, checkpointsTotal;
        public int skillsFound, skillsTotal;
        public int upgradesFound, upgradesTotal;
        public bool discovered;

        // Sin nada que contar: 100% solo si ya se descubrió.
        public int Percent
        {
            get
            {
                int total = checkpointsTotal + upgradesTotal + skillsTotal;
                int found = checkpointsFound + upgradesFound + skillsFound;
                if (total == 0) return discovered ? 100 : 0;
                return Mathf.RoundToInt(100f * found / total);
            }
        }
    }

    private Tally Count(IEnumerable<MapZoneData> zonesToCount)
    {
        var t = new Tally();

        foreach (MapZoneData zone in zonesToCount)
        {
            t.discovered |= HasDiscoveredRegion(zone);

            foreach (MapZoneData.Region region in zone.regions)
            {
                if (region == null || region.checkpoint == null) continue;

                t.checkpointsTotal++;

                if (!IsDiscovered(region)) continue;
                t.checkpointsFound++;
            }

            foreach (MapZoneData.UpgradeCollectible upgrade in zone.upgradePickups)
            {
                if (upgrade == null || upgrade.pickup == null) continue;

                t.upgradesTotal++;
                if (!IsCollected(upgrade.pickup)) continue;
                t.upgradesFound++;
            }

            foreach (Pickup_Data skill in zone.skillPickups)
            {
                if (skill == null) continue;

                t.skillsTotal++;
                if (IsCollected(skill)) t.skillsFound++;
            }
        }

        return t;
    }

    // Con pisos: las filas son del piso elegido y abajo sale el total del nivel.
    private void UpdateProgress(List<MapZoneData> floors, MapZoneData current)
    {
        bool byFloor = floors.Count > 1;
        Tally shown = Count(byFloor ? new[] { current } : floors);

        SetRow(checkpointsText, "Checkpoints", shown.checkpointsFound, shown.checkpointsTotal);
        SetRow(upgradePointsText, "Altares de mejora", shown.upgradesFound, shown.upgradesTotal);
        SetRow(skillsText, "Habilidades", shown.skillsFound, shown.skillsTotal);

        string floorName = FloorLabel(current, floors.IndexOf(current));
        TextMeshProUGUI progressTitle = ProgressTitle();
        if (progressTitle != null)
            progressTitle.text = byFloor ? $"Progreso: {floorName}" : "Progreso de la zona";

        if (completionText == null) return;

        completionText.text = byFloor
            ? $"{floorName}: <b>{shown.Percent}%</b>   ·   Nivel: <b>{Count(floors).Percent}%</b>"
            : $"Zona completada: <b>{shown.Percent}%</b>";
    }

    private TextMeshProUGUI ProgressTitle()
    {
        Transform parent = checkpointsText != null ? checkpointsText.transform.parent : null;
        Transform title = parent != null ? parent.Find("Title") : null;
        return title != null ? title.GetComponent<TextMeshProUGUI>() : null;
    }

    private static void SetRow(TextMeshProUGUI text, string label, int found, int total)
    {
        if (text == null) return;

        text.text = total > 0
            ? $"{label}<pos=70%><b>{found} / {total}</b>"
            : $"{label}<pos=70%>-";
    }

    private static bool IsCollected(Pickup_Data pickup) =>
        pickup != null && !string.IsNullOrWhiteSpace(pickup.PickupID) &&
        Pickup_Manager.Instance != null && Pickup_Manager.Instance.IsCollected(pickup);

    // =========================
    // Descubrimiento
    // =========================

    private void CollectDiscovered()
    {
        discoveredIDs.Clear();

        if (Checkpoints_Manager.Instance == null) return;

        foreach (DiscoveredCheckpoint checkpoint in Checkpoints_Manager.Instance.GetDiscoveredCheckpoints())
            if (checkpoint != null && !string.IsNullOrEmpty(checkpoint._checkpointID)) discoveredIDs.Add(checkpoint._checkpointID);
    }

    private bool IsDiscovered(MapZoneData.Region region) =>
        region != null && region.checkpoint != null && discoveredIDs.Contains(region.checkpoint.checkpointID);

    private bool IsPending(MapZoneData.Region region) =>
        IsDiscovered(region) && pendingReveal.Contains(region.checkpoint.checkpointID);

    private bool HasPendingReveal(MapZoneData zone)
    {
        if (MapExploration.IsPending(zone)) return true;

        foreach (MapZoneData.Region region in zone.regions)
            if (IsPending(region)) return true;

        return false;
    }

    private bool HasDiscoveredRegion(MapZoneData zone)
    {
        if (MapExploration.IsVisited(zone)) return true;

        foreach (MapZoneData.Region region in zone.regions)
            if (IsDiscovered(region)) return true;

        return false;
    }

    // Zona a la que pertenece un checkpoint y si es el primero descubierto en ella.
    public MapZoneData FindZone(CheckpointData checkpoint, out bool firstInZone)
    {
        firstInZone = false;
        if (checkpoint == null) return null;

        CollectDiscovered();

        foreach (MapZoneData zone in zones)
        {
            if (zone == null) continue;

            bool contains = false;
            int discovered = 0;

            foreach (MapZoneData.Region region in zone.regions)
            {
                if (region == null || region.checkpoint == null) continue;
                if (region.checkpoint.checkpointID == checkpoint.checkpointID) contains = true;
                else if (IsDiscovered(region)) discovered++;
            }

            if (!contains) continue;

            firstInZone = discovered == 0;
            return zone;
        }

        return null;
    }

    // =========================
    // Neblina
    // =========================

    // Prepara los datos de la niebla. Devuelve true si hay regiones nuevas que animar.
    private bool BuildFog(MapZoneData zone)
    {
        if (fogImage == null) return false;

        var fogRect = fogImage.rectTransform;
        fogRect.anchorMin = new Vector2(-fogOverflow, -fogOverflow);
        fogRect.anchorMax = new Vector2(1f + fogOverflow, 1f + fogOverflow);
        fogRect.offsetMin = Vector2.zero;
        fogRect.offsetMax = Vector2.zero;

        float aspect = zone.Aspect;
        int width = aspect >= 1f ? fogResolution : Mathf.Max(8, Mathf.RoundToInt(fogResolution * aspect));
        int height = aspect >= 1f ? Mathf.Max(8, Mathf.RoundToInt(fogResolution / aspect)) : fogResolution;
        int count = width * height;

        if (fogTexture == null || fogTexture.width != width || fogTexture.height != height)
        {
            if (fogTexture != null) Destroy(fogTexture);

            fogTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "MinimapFog"
            };

            fogPixels = new Color32[count];
            baseReveal = new float[count];
            newReveal = new float[count];
            revealOrder = new float[count];
            cloud = new float[count];
            edgeFade = new float[count];
        }

        Vector3 size = zone.worldBounds.size;
        Vector2 origin = new(zone.worldBounds.min.x, zone.worldBounds.min.z);
        float span = 1f + fogOverflow * 2f;
        float edgeWidth = fogOverflow / span;
        float inner = 1f - edgeSoftness;
        float feather = Mathf.Max(0.5f, shapeFeather);
        bool anyNew = false;

        var regions = new List<(MapZoneData.Region region, bool isNew, Vector2 center, Vector2[] shape, float reach)>();
        foreach (MapZoneData.Region region in zone.regions)
        {
            if (!IsDiscovered(region)) continue;

            Vector3 mapPosition = zone.ToMap(region.worldPosition);
            Vector2 center = new Vector2(mapPosition.x, mapPosition.z) - origin;
            Vector2[] shape = null;
            float reach = region.revealRadius;

            if (region.HasShape)
            {
                shape = new Vector2[region.shape.Count];
                reach = 1f;
                for (int i = 0; i < shape.Length; i++)
                {
                    shape[i] = zone.ToMap(region.shape[i]) - origin;
                    reach = Mathf.Max(reach, Vector2.Distance(shape[i], center));
                }
            }

            bool isNew = IsPending(region);
            anyNew |= isNew;
            regions.Add((region, isNew, center, shape, reach));
        }

        // Todo el mapa a la vez: zonas que se descubren al entrar, o al tener todos sus checkpoints.
        int checkpointRegions = zone.regions.Count(r => r != null && r.checkpoint != null);
        bool allCheckpoints = checkpointRegions > 0 && regions.Count(r => r.region.checkpoint != null) >= checkpointRegions;
        bool lastWasNew = allCheckpoints && regions.Any(r => r.isNew);

        bool areaKnown = MapExploration.IsVisited(zone) || allCheckpoints;
        bool areaNew = MapExploration.IsPending(zone) || lastWasNew;
        anyNew |= areaNew;

        // Desde el checkpoint recién descubierto (o el centro) hacia afuera.
        Vector2 fullOrigin = new(size.x * 0.5f, size.z * 0.5f);
        foreach (var r in regions)
            if (r.isNew) { fullOrigin = r.center; break; }
        float fullReach = Mathf.Max(1f, new Vector2(size.x, size.z).magnitude);

        for (int y = 0; y < height; y++)
        {
            float v = -fogOverflow + (y + 0.5f) / height * span;

            for (int x = 0; x < width; x++)
            {
                int index = y * width + x;
                float u = -fogOverflow + (x + 0.5f) / width * span;
                var point = new Vector2(u * size.x, v * size.z);

                float c = Mathf.PerlinNoise(u * cloudScale * aspect + 13.1f, v * cloudScale + 7.7f) * 0.65f +
                          Mathf.PerlinNoise(u * cloudScale * aspect * 2.7f + 3.3f, v * cloudScale * 2.7f + 41.2f) * 0.35f;
                cloud[index] = c;

                float edge = Mathf.Min(Mathf.Min((x + 0.5f) / width, 1f - (x + 0.5f) / width),
                                       Mathf.Min((y + 0.5f) / height, 1f - (y + 0.5f) / height));
                edgeFade[index] = edgeWidth > 0f ? Mathf.SmoothStep(0f, 1f, edge / edgeWidth) : 1f;

                float wave = (c - 0.5f) * 2f * edgeNoise;
                float known = 0f, fresh = 0f, order = 1f;

                foreach (var r in regions)
                {
                    float reveal;
                    if (r.shape != null)
                    {
                        float signed = SignedDistance(point, r.shape) + wave * feather * 2f;
                        reveal = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-feather, feather, signed));
                    }
                    else
                    {
                        float distance = Vector2.Distance(point, r.center) / (r.reach * (1f + wave));
                        reveal = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, 1f, distance));
                    }

                    if (reveal <= 0f) continue;

                    if (!r.isNew)
                    {
                        known = Mathf.Max(known, reveal);
                        continue;
                    }

                    fresh = Mathf.Max(fresh, reveal);
                    float spread = Mathf.Clamp01(Vector2.Distance(point, r.center) / r.reach * 0.75f + c * 0.25f);
                    order = Mathf.Min(order, spread);
                }

                if (areaKnown && areaNew)
                {
                    if (known < 1f) fresh = 1f;
                    order = Mathf.Min(order, Mathf.Clamp01(Vector2.Distance(point, fullOrigin) / fullReach * 1.2f + c * 0.25f));
                }
                else if (areaKnown) known = 1f;

                baseReveal[index] = known;
                newReveal[index] = fresh;
                revealOrder[index] = order;
            }
        }

        fogImage.texture = fogTexture;
        return anyNew;
    }

    // progress: 0 = lo nuevo sigue tapado, 1 = lo nuevo ya se ve.
    private void ComposeFog(float progress)
    {
        if (fogTexture == null || fogPixels == null) return;

        float front = progress * 1.17f;

        for (int i = 0; i < fogPixels.Length; i++)
        {
            float fresh = newReveal[i] * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(revealOrder[i] - 0.15f, revealOrder[i] + 0.02f, front));
            float reveal = Mathf.Max(baseReveal[i], fresh);

            // Brillo suave en el borde que se va abriendo.
            float glow = newReveal[i] > 0f && progress < 1f ? Mathf.Clamp01(1f - Mathf.Abs(front - revealOrder[i]) * 8f) * 0.5f : 0f;

            Color color = Color.Lerp(mistColor, mistHighlight, cloud[i] * 0.8f + glow);
            color.a = mistColor.a * (0.8f + cloud[i] * 0.2f) * edgeFade[i] * (1f - reveal);
            fogPixels[i] = color;
        }

        fogTexture.SetPixels32(fogPixels);
        fogTexture.Apply(false);
    }

    private IEnumerator RevealRoutine(MapZoneData zone)
    {
        foreach (RectTransform icon in pendingIcons) icon.localScale = Vector3.zero;

        if (revealSound != null)
        {
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.ignoreListenerPause = true;
                if (Audio_Manager.Instance != null) audioSource.outputAudioMixerGroup = Audio_Manager.Instance.SFXGroup;
            }
            audioSource.PlayOneShot(revealSound, revealVolume);
        }

        float elapsed = 0f;
        while (elapsed < revealDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / revealDuration);
            ComposeFog(progress);

            // Los iconos nuevos aparecen al final con un pequeño rebote.
            float iconT = Mathf.InverseLerp(0.65f, 1f, progress);
            float scale = iconT <= 0f ? 0f : EaseOutBack(iconT);
            foreach (RectTransform icon in pendingIcons) icon.localScale = Vector3.one * scale;

            yield return null;
        }

        ComposeFog(1f);
        foreach (RectTransform icon in pendingIcons) icon.localScale = Vector3.one;

        foreach (MapZoneData.Region region in zone.regions)
            if (region != null && region.checkpoint != null) pendingReveal.Remove(region.checkpoint.checkpointID);
        MapExploration.ClearPending(zone);

        revealRoutine = null;
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float k = t - 1f;
        return 1f + c3 * k * k * k + c1 * k * k;
    }

    private static float SignedDistance(Vector2 p, Vector2[] polygon)
    {
        float minSqr = float.MaxValue;
        bool inside = false;

        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[j], b = polygon[i];
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            minSqr = Mathf.Min(minSqr, (p - (a + ab * t)).sqrMagnitude);

            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }

        float distance = Mathf.Sqrt(minSqr);
        return inside ? -distance : distance;
    }

    // =========================
    // Marcadores
    // =========================

    private void BuildIcons(MapZoneData zone)
    {
        foreach (RectTransform icon in spawnedIcons)
            if (icon != null) Destroy(icon.gameObject);
        spawnedIcons.Clear();
        pendingIcons.Clear();

        if (checkpointIconTemplate == null || iconLayer == null) return;

        checkpointIconTemplate.gameObject.SetActive(false);

        foreach (MapZoneData.Region region in zone.regions)
        {
            if (!IsDiscovered(region)) continue;

            RectTransform icon = Instantiate(checkpointIconTemplate, iconLayer);
            icon.name = "Checkpoint_" + region.checkpoint.checkpointID;
            PlaceAt(icon, zone.WorldToNormalized(region.worldPosition));

            TextMeshProUGUI label = icon.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.gameObject.SetActive(showCheckpointNames);
                label.text = region.checkpoint.checkpointName;
                label.color = checkpointNameColor;
                label.outlineColor = checkpointNameOutline;
                label.outlineWidth = checkpointNameOutlineWidth;
            }

            icon.gameObject.SetActive(true);
            spawnedIcons.Add(icon);
            if (IsPending(region)) pendingIcons.Add(icon);
        }

        if (playerMarker != null) playerMarker.SetAsLastSibling();
    }

    private void PlacePlayer(MapZoneData zone)
    {
        if (playerMarker == null) return;

        Transform player = GetPlayer();
        bool inZone = player != null && zone.Contains(player.position);

        playerMarker.gameObject.SetActive(inZone);
        if (!inZone) return;

        PlaceAt(playerMarker, zone.WorldToNormalized(player.position));

        Transform facing = GetPlayerModel() ?? player;
        playerMarker.localRotation = Quaternion.Euler(0f, 0f, -(facing.eulerAngles.y - zone.captureRotation));
    }

    private static void PlaceAt(RectTransform target, Vector2 normalized)
    {
        normalized = new Vector2(Mathf.Clamp01(normalized.x), Mathf.Clamp01(normalized.y));
        target.anchorMin = normalized;
        target.anchorMax = normalized;
        target.anchoredPosition = Vector2.zero;
    }

    private static Transform GetPlayerModel()
    {
        PlayerControl player = PlayerSpawn_Manager.Instance != null ? PlayerSpawn_Manager.Instance.CurrentPlayerControl : null;
        return player != null && player.Model != null ? player.Model : null;
    }

    private static Transform GetPlayer()
    {
        PlayerControl player = PlayerSpawn_Manager.Instance != null ? PlayerSpawn_Manager.Instance.CurrentPlayerControl : null;
        return player != null ? player.transform : null;
    }
}
