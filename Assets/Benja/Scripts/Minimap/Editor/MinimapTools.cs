using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MinimapTools : EditorWindow
{
    private const string TextureFolder = "Assets/Benja/Minimap/Textures";
    private const string SpriteFolder = "Assets/Benja/Minimap/Sprites";

    private enum MapStyle { Pergamino, Original, OriginalAtenuado }

    private MapZoneData zone;
    private int resolution = 1024;
    private float padding = 0.05f;
    private MapStyle style = MapStyle.Pergamino;
    private Color paperColor = new(0.93f, 0.86f, 0.70f);
    private Color inkColor = new(0.22f, 0.16f, 0.11f);
    private Color backgroundColor = new(0f, 0f, 0f, 0f);
    private float brightness = 1f;
    private bool evenLighting;
    private bool solidWalls = true;
    private string wallLayer = "Wall";
    private Color wallColor = new(0.12f, 0.06f, 0.19f, 1f);
    private float cropLeft, cropRight, cropTop, cropBottom;

    // Color clave que se pinta detrás del nivel y luego se reemplaza por el fondo elegido.
    private static readonly Color KeyColor = new(1f, 0f, 1f, 1f);

    [MenuItem("Blue Impact/Minimapa/Capturar zona")]
    private static void Open() => GetWindow<MinimapTools>("Minimapa");

    private void OnEnable() => SceneView.duringSceneGui += DrawBounds;
    private void OnDisable() => SceneView.duringSceneGui -= DrawBounds;

    private Vector2 scroll;

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawWindow();
        EditorGUILayout.EndScrollView();
    }

    private void DrawWindow()
    {
        EditorGUILayout.HelpBox(
            "1. Abre la escena de la zona (sola, o cierra las otras zonas).\n" +
            "2. Elige o crea su MapZoneData.\n" +
            "3. Pulsa 'Todo'. Luego ajusta límites, altura de corte y radios si hace falta y vuelve a capturar.",
            MessageType.Info);

        zone = (MapZoneData)EditorGUILayout.ObjectField("Zona", zone, typeof(MapZoneData), false);

        if (GUILayout.Button("Crear MapZoneData para la escena activa")) CreateZoneForActiveScene();

        if (zone == null) return;

        DrawFloorControls();

        EditorGUILayout.Space();
        resolution = EditorGUILayout.IntSlider("Resolución (lado mayor)", resolution, 256, 2048);
        padding = EditorGUILayout.Slider(new GUIContent("Margen", "Espacio alrededor del nivel en la foto (y al calcular límites)."), padding, 0f, 0.3f);
        EditorGUI.BeginChangeCheck();
        float rotation = EditorGUILayout.Slider(new GUIContent("Rotación", "Gira el mapa (grados en Y) si el nivel no está recto. Después: Calcular límites (o Límites de la selección) y Capturar imagen."), zone.captureRotation, -180f, 180f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(zone, "Rotación del mapa");
            zone.captureRotation = rotation;
            EditorUtility.SetDirty(zone);
            SceneView.RepaintAll();
        }
        style = (MapStyle)EditorGUILayout.EnumPopup("Estilo", style);

        if (style == MapStyle.Pergamino)
        {
            paperColor = EditorGUILayout.ColorField("Papel", paperColor);
            inkColor = EditorGUILayout.ColorField("Tinta", inkColor);
        }

        backgroundColor = EditorGUILayout.ColorField(new GUIContent("Fondo", "Lo que no es nivel. Alfa 0 = transparente (se ve la hoja del Journal)."), backgroundColor, true, true, false);
        brightness = EditorGUILayout.Slider("Brillo", brightness, 0.5f, 3f);

        evenLighting = EditorGUILayout.Toggle(new GUIContent("Luz pareja desde arriba", "Luz temporal sin sombras para que pisos y paredes no salgan negros."), evenLighting);
        solidWalls = EditorGUILayout.Toggle(new GUIContent("Paredes en color sólido", "Pinta las paredes de un solo color para que se lean como líneas."), solidWalls);
        if (solidWalls)
        {
            EditorGUI.indentLevel++;
            wallLayer = EditorGUILayout.TextField("Layer de paredes", wallLayer);
            wallColor = EditorGUILayout.ColorField("Color de paredes", wallColor);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space();
        Scene scene = SceneManager.GetSceneByName(zone.sceneName);
        if (!scene.isLoaded)
            EditorGUILayout.HelpBox($"La escena '{zone.sceneName}' no está abierta.", MessageType.Warning);

        using (new EditorGUI.DisabledScope(!scene.isLoaded))
        {
            if (GUILayout.Button("Todo (límites + checkpoints + captura)", GUILayout.Height(30)))
            {
                CalculateBounds(scene);
                ReadCheckpoints(scene);
                Capture(scene);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Calcular límites")) CalculateBounds(scene);
            if (GUILayout.Button(new GUIContent("Límites de la selección", "Usa solo los objetos seleccionados en la jerarquía (ej. el pueblo dentro de la cueva)."))) BoundsFromSelection();
            if (GUILayout.Button(new GUIContent("Leer checkpoints", "Checkpoints, puntos de mejora y habilidades de la escena."))) ReadCheckpoints(scene);
            if (GUILayout.Button("Capturar imagen")) Capture(scene);
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(new GUIContent("Ocultar selección al capturar", "Agrega los nombres de los objetos seleccionados a 'Hide When Capturing' (ej. el techo de la cueva)."))) HideSelection();
        if (GUILayout.Button("Ver lista de ocultos", GUILayout.Width(140))) Selection.activeObject = zone;
        EditorGUILayout.EndHorizontal();

        DrawRegionList();

        if (zone.mapTexture != null)
        {
            Rect rect = GUILayoutUtility.GetAspectRect(zone.Aspect, GUILayout.MaxHeight(300));
            EditorGUI.DrawTextureTransparent(rect, zone.mapTexture, ScaleMode.ScaleToFit);
            DrawCropOverlay(rect);
            DrawCropControls();
        }
    }

    // =========================
    // Recorte (sin salir de Unity, para que los límites sigan cuadrando)
    // =========================

    private void DrawCropOverlay(Rect rect)
    {
        var shade = new Color(0f, 0f, 0f, 0.6f);
        float left = rect.width * cropLeft, right = rect.width * cropRight;
        float top = rect.height * cropTop, bottom = rect.height * cropBottom;

        EditorGUI.DrawRect(new Rect(rect.x, rect.y, left, rect.height), shade);
        EditorGUI.DrawRect(new Rect(rect.xMax - right, rect.y, right, rect.height), shade);
        EditorGUI.DrawRect(new Rect(rect.x + left, rect.y, rect.width - left - right, top), shade);
        EditorGUI.DrawRect(new Rect(rect.x + left, rect.yMax - bottom, rect.width - left - right, bottom), shade);
    }

    private void DrawCropControls()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Recortar imagen (ajusta los límites solo)", EditorStyles.boldLabel);
        cropLeft = EditorGUILayout.Slider("Izquierda", cropLeft, 0f, 0.45f);
        cropRight = EditorGUILayout.Slider("Derecha", cropRight, 0f, 0.45f);
        cropTop = EditorGUILayout.Slider("Arriba", cropTop, 0f, 0.45f);
        cropBottom = EditorGUILayout.Slider("Abajo", cropBottom, 0f, 0.45f);

        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(cropLeft + cropRight + cropTop + cropBottom <= 0f))
        {
            if (GUILayout.Button("Aplicar recorte")) ApplyCrop();
            if (GUILayout.Button("Reiniciar", GUILayout.Width(90))) cropLeft = cropRight = cropTop = cropBottom = 0f;
        }
        EditorGUILayout.EndHorizontal();
    }

    private void ApplyCrop()
    {
        string path = AssetDatabase.GetAssetPath(zone.mapTexture);
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!source.LoadImage(File.ReadAllBytes(path)))
        {
            EditorUtility.DisplayDialog("Minimapa", "No pude leer la imagen del mapa.", "OK");
            return;
        }

        int w = source.width, h = source.height;
        int x0 = Mathf.RoundToInt(w * cropLeft), x1 = w - Mathf.RoundToInt(w * cropRight);
        int y0 = Mathf.RoundToInt(h * cropBottom), y1 = h - Mathf.RoundToInt(h * cropTop);

        var cropped = new Texture2D(x1 - x0, y1 - y0, TextureFormat.RGBA32, false);
        cropped.SetPixels(source.GetPixels(x0, y0, x1 - x0, y1 - y0));
        cropped.Apply();
        DestroyImmediate(source);

        Bounds b = zone.worldBounds;
        Vector3 min = b.min, size = b.size;
        float minX = min.x + size.x * x0 / w, maxX = min.x + size.x * x1 / w;
        float minZ = min.z + size.z * y0 / h, maxZ = min.z + size.z * y1 / h;

        Undo.RecordObject(zone, "Recortar mapa");
        zone.worldBounds = new Bounds(new Vector3((minX + maxX) * 0.5f, b.center.y, (minZ + maxZ) * 0.5f),
                                      new Vector3(maxX - minX, b.size.y, maxZ - minZ));

        SaveTexture(cropped);
        DestroyImmediate(cropped);

        cropLeft = cropRight = cropTop = cropBottom = 0f;
        SceneView.RepaintAll();
    }

    private void DrawBounds(SceneView view)
    {
        if (zone == null) return;

        Handles.color = new Color(1f, 0.75f, 0.2f, 0.9f);
        using (new Handles.DrawingScope(Matrix4x4.Rotate(Quaternion.Euler(0f, zone.captureRotation, 0f))))
            Handles.DrawWireCube(zone.worldBounds.center, zone.worldBounds.size);

        foreach (MapZoneData.Region region in zone.regions)
        {
            if (region == null) continue;

            if (region.HasShape) DrawShapeHandles(zone, region);
            else DrawCircleHandle(zone, region);
        }
    }

    public static void DrawRegionHandles(MapZoneData zone)
    {
        foreach (MapZoneData.Region region in zone.regions)
        {
            if (region == null) continue;

            if (region.HasShape) DrawShapeHandles(zone, region);
            else DrawCircleHandle(zone, region);
        }
    }

    public static bool IsEditing(MapZoneData data) => HasOpenInstances<MinimapTools>() && GetWindow<MinimapTools>(false, null, false).zone == data;

    private static void DrawCircleHandle(MapZoneData zone, MapZoneData.Region region)
    {
        Handles.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        EditorGUI.BeginChangeCheck();
        float radius = Handles.RadiusHandle(Quaternion.identity, region.worldPosition, region.revealRadius, true);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(zone, "Radio de región");
            region.revealRadius = Mathf.Max(1f, radius);
            EditorUtility.SetDirty(zone);
        }
    }

    // Arrastra los puntos. Clic en un "+" agrega un punto en ese lado. Ctrl + clic en un punto lo borra.
    private static void DrawShapeHandles(MapZoneData zone, MapZoneData.Region region)
    {
        float y = region.worldPosition.y;
        int count = region.shape.Count;
        var corners = new Vector3[count + 1];
        for (int i = 0; i < count; i++) corners[i] = new Vector3(region.shape[i].x, y, region.shape[i].y);
        corners[count] = corners[0];

        Handles.color = new Color(0.3f, 1f, 0.6f, 1f);
        Handles.DrawAAPolyLine(4f, corners);
        Handles.Label(region.worldPosition + Vector3.up * 2f, region.checkpoint != null ? region.checkpoint.checkpointName : "Región");

        bool control = Event.current.control || Event.current.command;

        for (int i = 0; i < count; i++)
        {
            float size = HandleUtility.GetHandleSize(corners[i]) * 0.08f;

            if (control)
            {
                Handles.color = Color.red;
                if (count > 3 && Handles.Button(corners[i], Quaternion.identity, size, size, Handles.DotHandleCap))
                {
                    Undo.RecordObject(zone, "Borrar punto");
                    region.shape.RemoveAt(i);
                    EditorUtility.SetDirty(zone);
                    return;
                }
                continue;
            }

            Handles.color = new Color(0.3f, 1f, 0.6f, 1f);
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(corners[i], size, Vector3.zero, Handles.DotHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(zone, "Mover punto");
                region.shape[i] = new Vector2(moved.x, moved.z);
                EditorUtility.SetDirty(zone);
            }
        }

        if (control) return;

        Handles.color = new Color(1f, 1f, 1f, 0.8f);
        for (int i = 0; i < count; i++)
        {
            Vector3 middle = (corners[i] + corners[i + 1]) * 0.5f;
            float size = HandleUtility.GetHandleSize(middle) * 0.05f;

            if (Handles.Button(middle, Quaternion.identity, size, size, Handles.CubeHandleCap))
            {
                Undo.RecordObject(zone, "Agregar punto");
                region.shape.Insert(i + 1, new Vector2(middle.x, middle.z));
                EditorUtility.SetDirty(zone);
                return;
            }
        }
    }

    private void DrawRegionList() => DrawRegionList(zone);

    public static void DrawRegionList(MapZoneData zone)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Regiones (qué revela cada checkpoint)", EditorStyles.boldLabel);

        if (zone.regions.Count == 0)
        {
            EditorGUILayout.HelpBox("Pulsa 'Leer checkpoints' primero.", MessageType.None);
            return;
        }

        foreach (MapZoneData.Region region in zone.regions)
        {
            if (region == null) continue;

            EditorGUILayout.BeginHorizontal();
            string name = region.checkpoint != null ? region.checkpoint.checkpointName : "(sin checkpoint)";
            EditorGUILayout.LabelField(name, region.HasShape ? $"Forma ({region.shape.Count} puntos)" : $"Círculo ({region.revealRadius:0} m)");

            if (!region.HasShape && GUILayout.Button("Usar forma", GUILayout.Width(100)))
            {
                Undo.RecordObject(zone, "Crear forma");
                region.shape.Clear();
                float r = region.revealRadius * 0.8f;
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI * 2f / 6f;
                    region.shape.Add(new Vector2(region.worldPosition.x + Mathf.Cos(a) * r, region.worldPosition.z + Mathf.Sin(a) * r));
                }
                EditorUtility.SetDirty(zone);
                SceneView.RepaintAll();
            }
            else if (region.HasShape && GUILayout.Button("Volver a círculo", GUILayout.Width(100)))
            {
                Undo.RecordObject(zone, "Volver a círculo");
                region.shape.Clear();
                EditorUtility.SetDirty(zone);
                SceneView.RepaintAll();
            }

            if (GUILayout.Button("Ver", GUILayout.Width(40)) && SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(region.worldPosition, Quaternion.Euler(90f, 0f, 0f), region.revealRadius * 2.5f);

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.HelpBox(
            "Forma: arrastra los puntos verdes en la Scene View. Clic en un cuadrito blanco agrega un punto en ese lado. Ctrl + clic en un punto lo borra.\n" +
            "Círculo: arrastra el borde para cambiar el radio.",
            MessageType.None);
    }

    // =========================
    // Datos
    // =========================

    private void CreateZoneForActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        EnsureFolder("Assets/Benja/Minimap/Zones");

        string path = AssetDatabase.GenerateUniqueAssetPath($"Assets/Benja/Minimap/Zones/MapZone_{scene.name}.asset");
        var data = CreateInstance<MapZoneData>();
        data.sceneName = scene.name;
        data.displayName = NiceZoneName(scene.name);

        AssetDatabase.CreateAsset(data, path);
        AssetDatabase.SaveAssets();
        zone = data;
        Selection.activeObject = data;
    }

    private void DrawFloorControls()
    {
        EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();
        bool useFloor = EditorGUILayout.Toggle(new GUIContent("Por pisos", "Este mapa es solo un piso del nivel. Cada piso es un MapZoneData aparte y una página del mapa."), zone.useFloor);
        float bottom = zone.floorBottom, top = zone.floorTop;

        if (useFloor)
        {
            EditorGUILayout.BeginHorizontal();
            bottom = EditorGUILayout.FloatField(new GUIContent("Suelo (Y)", "Lo que esté más abajo no sale."), bottom);
            if (GUILayout.Button(new GUIContent("Selección", "Toma la altura más baja de lo seleccionado."), GUILayout.Width(80)) && SelectionHeight(out float low, out _)) bottom = low;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            top = EditorGUILayout.FloatField(new GUIContent("Techo (Y)", "Lo que esté más arriba no sale."), top);
            if (GUILayout.Button(new GUIContent("Selección", "Toma la altura más alta de lo seleccionado."), GUILayout.Width(80)) && SelectionHeight(out _, out float high)) top = high;
            EditorGUILayout.EndHorizontal();
        }

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(zone, "Piso del mapa");
            zone.useFloor = useFloor;
            zone.floorBottom = bottom;
            zone.floorTop = Mathf.Max(bottom + 0.5f, top);
            EditorUtility.SetDirty(zone);
            SceneView.RepaintAll();
        }

        if (!zone.useFloor) return;

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(new GUIContent("Piso automático", "Selecciona UN bloque del suelo de este piso: se agrega solo todo lo que está conectado a esa altura (salas, pasillos, muebles). Los techos y los otros pisos quedan fuera. Puedes seleccionar un bloque por cada parte suelta.")))
            AutoFloorFromSelection();
        if (GUILayout.Button(new GUIContent("Piso exacto (selección)", "Usa exactamente lo seleccionado. Sirve para corregir lo que eligió el automático."), GUILayout.Width(170)))
            FloorFromSelection();
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Agregar otro piso de esta escena")) AddFloor();
    }

    private void FloorFromSelection()
    {
        if (!SelectionBounds(out _))
        {
            EditorUtility.DisplayDialog("Minimapa", "Selecciona en la jerarquía los bloques que forman este piso.", "OK");
            return;
        }

        Undo.RecordObject(zone, "Piso desde la selección");
        SetFloorObjects(Selection.gameObjects);
        CalculateBounds(Selection.activeGameObject.scene);
        SceneView.RepaintAll();

        Debug.Log($"[Minimapa] Piso '{zone.displayName}': {zone.floorObjects.Count} bloques, altura {zone.floorBottom:0.##} a {zone.floorTop:0.##}.");
    }

    private void AutoFloorFromSelection()
    {
        var seeds = Selection.gameObjects.SelectMany(g => g.GetComponentsInChildren<Renderer>()).Where(IsLevelRenderer).ToList();
        if (seeds.Count == 0)
        {
            EditorUtility.DisplayDialog("Minimapa", "Selecciona en la jerarquía un bloque del suelo de este piso.", "OK");
            return;
        }

        const float heightTolerance = 1.5f;
        const float touchGap = 0.3f;

        Scene scene = Selection.activeGameObject.scene;
        var candidates = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>()).Where(IsLevelRenderer).ToList();
        var included = new HashSet<Renderer>();

        // Desde cada bloque elegido, se expande a lo que lo toca y empieza a la misma altura.
        foreach (IGrouping<GameObject, Renderer> seedGroup in seeds.GroupBy(r => Selection.gameObjects.First(g => r.transform.IsChildOf(g.transform))))
        {
            // Altura donde se camina: la cara de arriba si el bloque es una losa, o su base si es una sala entera.
            Bounds main = seedGroup.OrderByDescending(r => r.bounds.size.x * r.bounds.size.z).First().bounds;
            float floorY = main.size.y < 3f ? main.max.y : main.min.y;

            // Paredes y muebles empiezan a esa altura; las losas del suelo (de cualquier grosor) terminan ahí.
            bool OnFloor(Renderer r) =>
                Mathf.Abs(r.bounds.min.y - floorY) <= heightTolerance ||
                (r.bounds.size.y < 4f && Mathf.Abs(r.bounds.max.y - floorY) <= heightTolerance);

            var band = candidates.Where(OnFloor).ToList();
            var queue = new Queue<Renderer>(seedGroup);
            foreach (Renderer seed in seedGroup) included.Add(seed);

            while (queue.Count > 0)
            {
                Bounds current = queue.Dequeue().bounds;
                current.Expand(touchGap * 2f);

                for (int i = band.Count - 1; i >= 0; i--)
                {
                    if (!current.Intersects(band[i].bounds)) continue;
                    if (included.Add(band[i])) queue.Enqueue(band[i]);
                    band.RemoveAt(i);
                }
            }

            // Lo que está dentro de esas salas aunque no toque el suelo (cosas sobre mesas, colgando, flotando).
            var rooms = included.Where(r => r.bounds.size.x * r.bounds.size.z >= 4f && OnFloor(r))
                                .Select(r => r.bounds).ToList();
            float roomTop = included.Where(OnFloor).Max(r => r.bounds.max.y);

            foreach (Renderer renderer in candidates)
            {
                if (included.Contains(renderer)) continue;

                Vector3 c = renderer.bounds.center;
                if (c.y < floorY - 3f || c.y > roomTop) continue;
                if (rooms.Any(room => c.x >= room.min.x && c.x <= room.max.x && c.z >= room.min.z && c.z <= room.max.z))
                    included.Add(renderer);
            }
        }

        Undo.RecordObject(zone, "Piso automático");
        SetFloorObjects(included.Select(r => r.gameObject));
        Selection.objects = included.Select(r => (Object)r.gameObject).ToArray();
        CalculateBounds(scene);
        SceneView.RepaintAll();

        Debug.Log($"[Minimapa] Piso '{zone.displayName}': {included.Count} objetos (quedaron seleccionados). Si falta o sobra algo, ajusta la selección y usa 'Piso exacto'.");
    }

    private static bool IsLevelRenderer(Renderer r) =>
        r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer);

    private void SetFloorObjects(IEnumerable<GameObject> objects)
    {
        zone.floorObjects.Clear();
        zone.floorVolumes.Clear();

        bool hasAll = false;
        Bounds all = default;

        foreach (GameObject go in objects)
        {
            bool has = false;
            Bounds volume = default;
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
                Encapsulate(ref volume, ref has, renderer.bounds);
            if (!has) continue;

            zone.floorObjects.Add(GetPath(go.transform));
            zone.floorVolumes.Add(volume);
            Encapsulate(ref all, ref hasAll, volume);
        }

        if (hasAll)
        {
            zone.floorBottom = all.min.y - 0.1f;
            zone.floorTop = all.max.y + 0.1f;
        }

        EditorUtility.SetDirty(zone);
    }

    // Ruta con el índice de cada hijo ("Nivel#0/Sala#3/Wall#12"), porque suele haber nombres repetidos.
    private static string GetPath(Transform t)
    {
        string segment = $"{t.name}#{t.GetSiblingIndex()}";
        return t.parent == null ? segment : GetPath(t.parent) + "/" + segment;
    }

    private HashSet<Transform> ResolveFloorObjects(Scene scene)
    {
        var result = new HashSet<Transform>();
        GameObject[] roots = scene.GetRootGameObjects();

        foreach (string path in zone.floorObjects)
        {
            if (string.IsNullOrEmpty(path)) continue;

            Transform current = null;
            foreach (string segment in path.Split('/'))
            {
                int hash = segment.LastIndexOf('#');
                string name = hash >= 0 ? segment.Substring(0, hash) : segment;
                int index = hash >= 0 && int.TryParse(segment.Substring(hash + 1), out int i) ? i : -1;

                Transform next = null;
                if (current == null)
                {
                    foreach (GameObject root in roots)
                        if (root.name == name && (index < 0 || root.transform.GetSiblingIndex() == index)) { next = root.transform; break; }
                    if (next == null)
                        foreach (GameObject root in roots)
                            if (root.name == name) { next = root.transform; break; }
                }
                else
                {
                    if (index >= 0 && index < current.childCount && current.GetChild(index).name == name) next = current.GetChild(index);
                    else next = current.Find(name);
                }

                current = next;
                if (current == null) break;
            }

            if (current != null) result.Add(current);
        }

        if (result.Count < zone.floorObjects.Count)
            Debug.LogWarning($"[Minimapa] '{zone.displayName}': {zone.floorObjects.Count - result.Count} objetos del piso ya no se encuentran (¿se movieron o renombraron?). Vuelve a crear el piso.");

        return result;
    }

    // Todo lo que esté dentro de las salas del piso (suelo, muebles...) aunque no se haya elegido.
    private bool InsideFloorRooms(Bounds bounds)
    {
        Vector3 c = bounds.center;
        if (c.y < zone.floorBottom - 3f || c.y > zone.floorTop) return false;

        foreach (Bounds room in zone.floorVolumes)
            if (c.x >= room.min.x && c.x <= room.max.x && c.z >= room.min.z && c.z <= room.max.z && c.y >= room.min.y - 3f && c.y <= room.max.y)
                return true;

        return false;
    }

    private static bool IsUnder(Transform t, HashSet<Transform> roots)
    {
        for (; t != null; t = t.parent)
            if (roots.Contains(t)) return true;
        return false;
    }

    private static bool SelectionBounds(out Bounds bounds)
    {
        bounds = default;
        bool has = false;

        foreach (GameObject selected in Selection.gameObjects)
            foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>())
                Encapsulate(ref bounds, ref has, renderer.bounds);

        return has;
    }

    private static bool SelectionHeight(out float low, out float high)
    {
        low = float.MaxValue;
        high = float.MinValue;

        foreach (GameObject selected in Selection.gameObjects)
            foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>())
            {
                low = Mathf.Min(low, renderer.bounds.min.y);
                high = Mathf.Max(high, renderer.bounds.max.y);
            }

        if (low <= high) return true;

        EditorUtility.DisplayDialog("Minimapa", "Selecciona en la jerarquía el suelo o las paredes de ese piso.", "OK");
        return false;
    }

    private void AddFloor()
    {
        string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(zone)).Replace('\\', '/');
        string baseName = System.Text.RegularExpressions.Regex.Replace(zone.name, "_Piso\\d+$", "");
        string baseTitle = System.Text.RegularExpressions.Regex.Replace(zone.displayName ?? "", " - Piso \\d+$", "");

        int floor = 2;
        while (AssetDatabase.LoadAssetAtPath<MapZoneData>($"{folder}/{baseName}_Piso{floor}.asset") != null) floor++;

        var data = CreateInstance<MapZoneData>();
        data.sceneName = zone.sceneName;
        data.displayName = $"{baseTitle} - Piso {floor}";
        data.captureRotation = zone.captureRotation;
        data.hideWhenCapturing = new List<string>(zone.hideWhenCapturing);
        data.useFloor = true;
        data.floorBottom = zone.floorTop;
        data.floorTop = zone.floorTop + (zone.floorTop - zone.floorBottom);
        data.worldBounds = zone.worldBounds;

        AssetDatabase.CreateAsset(data, $"{folder}/{baseName}_Piso{floor}.asset");
        AssetDatabase.SaveAssets();
        zone = data;
        Selection.activeObject = data;
    }

    // "Zone_02_WaterCity" -> "Water City"
    private static string NiceZoneName(string sceneName)
    {
        string[] parts = sceneName.Split('_');
        string last = parts.Length > 2 ? string.Join(" ", parts.Skip(2)) : sceneName;
        return System.Text.RegularExpressions.Regex.Replace(last, "(?<=[a-z])(?=[A-Z])", " ");
    }

    private void CalculateBounds(Scene scene)
    {
        bool has = false;
        Bounds bounds = default;
        HashSet<Transform> floorRoots = zone.HasFloorObjects ? ResolveFloorObjects(scene) : null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;
                if (floorRoots != null ? !IsUnder(renderer.transform, floorRoots) : !zone.InFloor(renderer.bounds)) continue;

                Encapsulate(ref bounds, ref has, ToMapBounds(renderer.bounds));
            }

            foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>())
            {
                if (terrain.terrainData == null) continue;
                Encapsulate(ref bounds, ref has, ToMapBounds(new Bounds(terrain.transform.position + terrain.terrainData.size * 0.5f, terrain.terrainData.size)));
            }
        }

        if (!has)
        {
            Debug.LogWarning($"[Minimapa] No encontré geometría en '{scene.name}'.");
            return;
        }

        float pad = Mathf.Max(bounds.size.x, bounds.size.z) * padding;
        bounds.Expand(new Vector3(pad * 2f, 0f, pad * 2f));

        Undo.RecordObject(zone, "Calcular límites del mapa");
        zone.worldBounds = bounds;
        EditorUtility.SetDirty(zone);
    }

    private void BoundsFromSelection()
    {
        bool has = false;
        Bounds bounds = default;

        foreach (GameObject selected in Selection.gameObjects)
            foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;
                if (!zone.InFloor(renderer.bounds)) continue;
                Encapsulate(ref bounds, ref has, ToMapBounds(renderer.bounds));
            }

        if (!has)
        {
            EditorUtility.DisplayDialog("Minimapa", "Selecciona en la jerarquía el objeto (o los objetos) que forman el nivel.", "OK");
            return;
        }

        float pad = Mathf.Max(bounds.size.x, bounds.size.z) * padding;
        bounds.Expand(new Vector3(pad * 2f, 0f, pad * 2f));

        Undo.RecordObject(zone, "Límites desde la selección");
        zone.worldBounds = bounds;
        EditorUtility.SetDirty(zone);
        SceneView.RepaintAll();
    }

    private void HideSelection()
    {
        if (Selection.gameObjects.Length == 0)
        {
            EditorUtility.DisplayDialog("Minimapa", "Selecciona en la jerarquía lo que no quieres en la foto (techo de la cueva, rocas...).", "OK");
            return;
        }

        Undo.RecordObject(zone, "Ocultar al capturar");
        foreach (GameObject selected in Selection.gameObjects)
            if (!zone.hideWhenCapturing.Contains(selected.name)) zone.hideWhenCapturing.Add(selected.name);
        EditorUtility.SetDirty(zone);
    }

    private Bounds ToMapBounds(Bounds world)
    {
        Vector3 min = world.min, max = world.max;
        var result = new Bounds(zone.ToMap(min), Vector3.zero);
        for (int i = 1; i < 8; i++)
            result.Encapsulate(zone.ToMap(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
        return result;
    }

    private static void Encapsulate(ref Bounds bounds, ref bool has, Bounds add)
    {
        if (!has) { bounds = add; has = true; }
        else bounds.Encapsulate(add);
    }

    private void ReadCheckpoints(Scene scene)
    {
        var found = new List<Checkpoint>();
        foreach (GameObject root in scene.GetRootGameObjects())
            found.AddRange(root.GetComponentsInChildren<Checkpoint>(true));

        float defaultRadius = Mathf.Max(zone.worldBounds.size.x, zone.worldBounds.size.z) * 0.2f;

        Undo.RecordObject(zone, "Leer checkpoints del mapa");

        if (zone.useFloor)
        {
            found.RemoveAll(c => !zone.InFloor(c.transform.position));
            zone.regions.RemoveAll(r => r.checkpoint != null && !found.Exists(c => c.Data == r.checkpoint));
        }

        foreach (Checkpoint checkpoint in found)
        {
            if (checkpoint.Data == null) continue;

            MapZoneData.Region region = zone.regions.Find(r => r.checkpoint == checkpoint.Data);
            if (region == null)
            {
                region = new MapZoneData.Region { checkpoint = checkpoint.Data, revealRadius = defaultRadius };
                zone.regions.Add(region);
            }

            region.worldPosition = checkpoint.transform.position;
        }

        // Coleccionables: puntos de mejora y habilidades.
        zone.upgradePickups.Clear();
        zone.skillPickups.Clear();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (UpgradePointPickup upgrade in root.GetComponentsInChildren<UpgradePointPickup>(true))
            {
                if (!zone.InFloor(upgrade.transform.position)) continue;
                var so = new SerializedObject(upgrade);
                var data = so.FindProperty("pickupData").objectReferenceValue as Pickup_Data;
                if (data == null) continue;

                zone.upgradePickups.Add(new MapZoneData.UpgradeCollectible
                {
                    pickup = data,
                    points = so.FindProperty("upgradePointsReward").intValue
                });
            }

            foreach (SkillPickup skill in root.GetComponentsInChildren<SkillPickup>(true))
            {
                if (!zone.InFloor(skill.transform.position)) continue;
                var data = new SerializedObject(skill).FindProperty("pickupData").objectReferenceValue as Pickup_Data;
                if (data != null && !zone.skillPickups.Contains(data)) zone.skillPickups.Add(data);
            }
        }

        EditorUtility.SetDirty(zone);
        Debug.Log($"[Minimapa] '{scene.name}': {found.Count} checkpoints, {zone.upgradePickups.Count} puntos de mejora, {zone.skillPickups.Count} habilidades.");
    }

    // =========================
    // Captura
    // =========================

    private void Capture(Scene scene)
    {
        Bounds b = zone.worldBounds;
        float aspect = zone.Aspect;
        int width = aspect >= 1f ? resolution : Mathf.Max(16, Mathf.RoundToInt(resolution * aspect));
        int height = aspect >= 1f ? Mathf.Max(16, Mathf.RoundToInt(resolution / aspect)) : resolution;
        float ceiling = zone.useFloor ? zone.floorTop : zone.captureCeiling > 0f ? zone.captureCeiling : b.max.y + 1f;

        // Oculta las otras escenas abiertas para que no salgan en la foto.
        var hidden = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene other = SceneManager.GetSceneAt(i);
            if (other == scene || !other.isLoaded) continue;

            foreach (GameObject root in other.GetRootGameObjects())
                if (root.activeSelf) { root.SetActive(false); hidden.Add(root); }
        }

        // Oculta techos y lo que indique la zona.
        var patterns = zone.hideWhenCapturing.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToList();
        if (patterns.Count > 0)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                {
                    if (!t.gameObject.activeSelf) continue;
                    if (!patterns.Any(n => t.name.IndexOf(n, System.StringComparison.OrdinalIgnoreCase) >= 0)) continue;

                    t.gameObject.SetActive(false);
                    hidden.Add(t.gameObject);
                }
            }
        }

        // Piso por bloques: solo se ven los bloques de este piso.
        var disabledRenderers = new List<Renderer>();
        if (zone.HasFloorObjects)
        {
            HashSet<Transform> floorRoots = ResolveFloorObjects(scene);
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || IsUnder(renderer.transform, floorRoots) || InsideFloorRooms(renderer.bounds)) continue;
                    renderer.enabled = false;
                    disabledRenderers.Add(renderer);
                }
        }

        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;

        AmbientMode ambientMode = RenderSettings.ambientMode;
        Color ambientLight = RenderSettings.ambientLight;
        GameObject tempLight = null;

        if (evenLighting)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f);

            tempLight = new GameObject("MinimapCaptureLight") { hideFlags = HideFlags.HideAndDontSave };
            Light light = tempLight.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            tempLight.transform.rotation = Quaternion.Euler(75f, 30f, 0f);
        }

        int wallLayerIndex = LayerMask.NameToLayer(wallLayer);

        var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        float shadowDistance = urpAsset != null ? urpAsset.shadowDistance : 0f;

        var cameraObject = new GameObject("MinimapCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };

        try
        {
            Camera cam = cameraObject.AddComponent<Camera>();

            // El agua y otros shaders transparentes leen la imagen opaca y la profundidad (refracción, espuma).
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.requiresColorOption = CameraOverrideOption.On;
            cameraData.requiresDepthOption = CameraOverrideOption.On;
            cameraData.renderPostProcessing = false;
            // Perspectiva casi plana desde muy lejos: se ve igual que una ortográfica, pero los shaders
            // que usan profundidad (agua) la calculan bien.
            const float fov = 2f;
            float distance = b.size.z * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float depthRange = zone.useFloor ? ceiling - zone.floorBottom + 3f : ceiling - b.min.y + 5f;
            cam.orthographic = false;
            cam.fieldOfView = fov;
            cam.aspect = aspect;
            cam.nearClipPlane = distance;
            cam.farClipPlane = distance + depthRange;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.targetTexture = rt;
            Vector3 lookAt = zone.ToWorld(new Vector3(b.center.x, 0f, b.center.z));
            cameraObject.transform.SetPositionAndRotation(new Vector3(lookAt.x, ceiling + distance, lookAt.z), Quaternion.Euler(90f, zone.captureRotation, 0f));

            if (urpAsset != null) urpAsset.shadowDistance = distance + depthRange;

            // Dos fotos (fondo negro y blanco): la diferencia da la transparencia real (agua, cristal...).
            cam.backgroundColor = Color.black;
            Texture2D onBlack = RenderTo(cam, rt);
            cam.backgroundColor = Color.white;
            Texture2D onWhite = RenderTo(cam, rt);
            Texture2D texture = ExtractAlpha(onBlack, onWhite);
            DestroyImmediate(onWhite);
            DestroyImmediate(onBlack);
            cam.backgroundColor = KeyColor;

            // Segunda foto solo con las paredes: donde aparezcan, se pintan de un color sólido.
            if (solidWalls && wallLayerIndex >= 0)
            {
                cam.cullingMask = 1 << wallLayerIndex;
                Texture2D walls = RenderTo(cam, rt);
                Color[] wallPixels = walls.GetPixels();
                Color[] pixels = texture.GetPixels();

                for (int i = 0; i < pixels.Length; i++)
                    if (!IsKey(wallPixels[i])) pixels[i] = new Color(wallColor.r, wallColor.g, wallColor.b, 1f);

                texture.SetPixels(pixels);
                texture.Apply();
                DestroyImmediate(walls);
            }

            texture = TrimToLevel(texture, b);

            ApplyStyle(texture);
            SaveTexture(texture);
            DestroyImmediate(texture);

            EditorUtility.DisplayDialog("Minimapa", $"Mapa de '{zone.displayName}' capturado.", "OK");
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Minimapa", "No se pudo capturar el mapa:\n" + e.Message, "OK");
        }
        finally
        {
            if (urpAsset != null) urpAsset.shadowDistance = shadowDistance;
            if (tempLight != null) DestroyImmediate(tempLight);
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambientLight;
            RenderSettings.fog = fog;
            foreach (GameObject root in hidden) if (root != null) root.SetActive(true);
            foreach (Renderer renderer in disabledRenderers) if (renderer != null) renderer.enabled = true;
            rt.Release();
            DestroyImmediate(rt);
            DestroyImmediate(cameraObject);
        }
    }

    private static Texture2D RenderTo(Camera cam, RenderTexture rt)
    {
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else cam.Render();

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        texture.Apply();
        RenderTexture.active = previous;
        return texture;
    }

    private static Texture2D ExtractAlpha(Texture2D onBlack, Texture2D onWhite)
    {
        Color[] b = onBlack.GetPixels();
        Color[] w = onWhite.GetPixels();
        var result = new Color[b.Length];

        for (int i = 0; i < b.Length; i++)
        {
            float alpha = Mathf.Clamp01(1f - ((w[i].r - b[i].r) + (w[i].g - b[i].g) + (w[i].b - b[i].b)) / 3f);

            result[i] = alpha <= 0.004f
                ? new Color(0f, 0f, 0f, 0f)
                : new Color(Mathf.Clamp01(b[i].r / alpha), Mathf.Clamp01(b[i].g / alpha), Mathf.Clamp01(b[i].b / alpha), alpha);
        }

        var texture = new Texture2D(onBlack.width, onBlack.height, TextureFormat.RGBA32, false);
        texture.SetPixels(result);
        texture.Apply();
        return texture;
    }

    private static bool IsKey(Color c) =>
        Mathf.Abs(c.r - KeyColor.r) < 0.12f && Mathf.Abs(c.g - KeyColor.g) < 0.12f && Mathf.Abs(c.b - KeyColor.b) < 0.12f;

    // Recorta el espacio vacío alrededor del nivel, deja el margen elegido y ajusta los límites de la zona.
    private Texture2D TrimToLevel(Texture2D source, Bounds bounds)
    {
        int w = source.width, h = source.height;
        Color[] pixels = source.GetPixels();
        int minX = w, minY = h, maxX = -1, maxY = -1;

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (pixels[y * w + x].a > 0.02f)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }

        if (maxX < 0) return source;

        int pad = Mathf.RoundToInt(Mathf.Max(maxX - minX, maxY - minY) * padding);
        minX = Mathf.Max(0, minX - pad);
        minY = Mathf.Max(0, minY - pad);
        maxX = Mathf.Min(w - 1, maxX + pad);
        maxY = Mathf.Min(h - 1, maxY + pad);

        int cw = maxX - minX + 1, ch = maxY - minY + 1;
        if (cw == w && ch == h) return source;

        var cropped = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
        cropped.SetPixels(source.GetPixels(minX, minY, cw, ch));
        cropped.Apply();
        DestroyImmediate(source);

        Vector3 min = bounds.min, size = bounds.size;
        float x0 = min.x + size.x * minX / w, x1 = min.x + size.x * (maxX + 1) / w;
        float z0 = min.z + size.z * minY / h, z1 = min.z + size.z * (maxY + 1) / h;

        Undo.RecordObject(zone, "Recortar mapa");
        zone.worldBounds = new Bounds(new Vector3((x0 + x1) * 0.5f, bounds.center.y, (z0 + z1) * 0.5f),
                                      new Vector3(x1 - x0, bounds.size.y, z1 - z0));
        EditorUtility.SetDirty(zone);

        return cropped;
    }

    private void ApplyStyle(Texture2D texture)
    {
        Color[] pixels = texture.GetPixels();

        for (int i = 0; i < pixels.Length; i++)
        {
            Color c = pixels[i];
            float alpha = c.a;

            if (alpha <= 0.004f)
            {
                pixels[i] = backgroundColor;
                continue;
            }

            bool wall = solidWalls && alpha >= 1f && c.r == wallColor.r && c.g == wallColor.g && c.b == wallColor.b;

            if (!wall)
            {
                c = new Color(Mathf.Clamp01(c.r * brightness), Mathf.Clamp01(c.g * brightness), Mathf.Clamp01(c.b * brightness));
                float luminance = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;

                c = style switch
                {
                    MapStyle.Pergamino => Color.Lerp(inkColor, paperColor, Mathf.Pow(Mathf.Clamp01(luminance * 1.25f), 0.8f)),
                    MapStyle.OriginalAtenuado => Color.Lerp(c, new Color(luminance, luminance, luminance), 0.5f) * 0.85f,
                    _ => c
                };
            }

            // Mezcla con el fondo según la transparencia (agua, etc.).
            float bgAlpha = backgroundColor.a * (1f - alpha);
            float outAlpha = alpha + bgAlpha;
            Color mixed = (c * alpha + backgroundColor * bgAlpha) / Mathf.Max(0.0001f, outAlpha);
            mixed.a = outAlpha;
            pixels[i] = mixed;
        }

        texture.SetPixels(pixels);
        texture.Apply();
    }

    private void SaveTexture(Texture2D texture)
    {
        EnsureFolder(TextureFolder);
        string path = zone.mapTexture != null
            ? AssetDatabase.GetAssetPath(zone.mapTexture)
            : $"{TextureFolder}/Map_{zone.name.Replace("MapZone_", "")}.png";

        File.WriteAllBytes(path, texture.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(path) is TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        Undo.RecordObject(zone, "Capturar mapa");
        zone.mapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        EditorUtility.SetDirty(zone);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Minimapa] Mapa guardado en {path}");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // =========================
    // Pestaña en el Journal
    // =========================

    [MenuItem("Blue Impact/Minimapa/Crear pestaña Mapa en el Journal")]
    private static void BuildJournalTab()
    {
        Journal_UI journal = FindFirstObjectByType<Journal_UI>(FindObjectsInactive.Include);
        if (journal == null)
        {
            EditorUtility.DisplayDialog("Minimapa", "No encontré el Journal. Abre Persistent_Scene y vuelve a intentarlo.", "OK");
            return;
        }

        var so = new SerializedObject(journal);
        if (so.FindProperty("mapPanel").objectReferenceValue != null)
        {
            EditorUtility.DisplayDialog("Minimapa", "El Journal ya tiene una pestaña de mapa.", "OK");
            return;
        }

        var logPanel = (GameObject)so.FindProperty("logPanel").objectReferenceValue;
        var logButton = (Button)so.FindProperty("logButton").objectReferenceValue;
        var inventoryButton = (Button)so.FindProperty("inventoryButton").objectReferenceValue;

        if (logPanel == null || logButton == null)
        {
            EditorUtility.DisplayDialog("Minimapa", "El Journal no tiene asignados el panel o el botón de Log.", "OK");
            return;
        }

        TMP_FontAsset font = logPanel.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
        Sprite arrow = LoadSprite($"{SpriteFolder}/MapPlayerArrow.png");
        Sprite checkpointIcon = LoadSprite($"{SpriteFolder}/MapCheckpointIcon.png");
        Sprite tabIcon = LoadSprite($"{SpriteFolder}/MapTabIcon.png");

        // Panel
        // Ocupa las dos páginas del libro (el panel de Log mide 100x100 y sus hijos van por fuera).
        var panelRect = CreateUI("MapPanel", logPanel.transform.parent);
        SetAnchors(panelRect, new Vector2(0.13f, 0.1f), new Vector2(0.87f, 0.85f));
        panelRect.SetSiblingIndex(logPanel.transform.GetSiblingIndex() + 1);

        TextMeshProUGUI title = CreateText("ZoneTitle", panelRect, font, "Zona", 46, FontStyles.Bold);
        SetAnchors(title.rectTransform, new Vector2(0.1f, 0.88f), new Vector2(0.9f, 0.98f));

        RectTransform area = CreateUI("MapArea", panelRect);
        SetAnchors(area, new Vector2(0.08f, 0.1f), new Vector2(0.92f, 0.86f));

        RectTransform mapRect = CreateUI("MapImage", area);
        var mapImage = mapRect.gameObject.AddComponent<RawImage>();
        mapImage.raycastTarget = false;
        var fitter = mapRect.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        Outline outline = mapRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.22f, 0.16f, 0.11f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);

        RectTransform fogRect = CreateUI("Fog", mapRect);
        Stretch(fogRect);
        var fog = fogRect.gameObject.AddComponent<RawImage>();
        fog.raycastTarget = false;

        RectTransform icons = CreateUI("Icons", mapRect);
        Stretch(icons);

        RectTransform iconTemplate = CreateUI("CheckpointIcon", icons);
        iconTemplate.sizeDelta = new Vector2(34f, 34f);
        var iconImage = iconTemplate.gameObject.AddComponent<Image>();
        iconImage.sprite = checkpointIcon;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        TextMeshProUGUI iconLabel = CreateText("Name", iconTemplate, font, "Checkpoint", 20, FontStyles.Bold);
        iconLabel.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        iconLabel.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        iconLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
        iconLabel.rectTransform.sizeDelta = new Vector2(260f, 30f);
        iconLabel.rectTransform.anchoredPosition = new Vector2(0f, -2f);
        iconLabel.color = new Color(0.22f, 0.16f, 0.11f);
        iconTemplate.gameObject.SetActive(false);

        RectTransform player = CreateUI("PlayerMarker", icons);
        player.sizeDelta = new Vector2(40f, 40f);
        var playerImage = player.gameObject.AddComponent<Image>();
        playerImage.sprite = arrow;
        playerImage.preserveAspect = true;
        playerImage.raycastTarget = false;

        TextMeshProUGUI empty = CreateText("EmptyMessage", panelRect, font,
            "Descubre un checkpoint para empezar a revelar el mapa.", 34, FontStyles.Normal);
        SetAnchors(empty.rectTransform, new Vector2(0.1f, 0.35f), new Vector2(0.9f, 0.65f));

        TextMeshProUGUI pageText = CreateText("PageText", panelRect, font, "1 / 1", 28, FontStyles.Normal);
        SetAnchors(pageText.rectTransform, new Vector2(0.35f, 0.02f), new Vector2(0.65f, 0.08f));

        Button previous = CreateArrowButton("PreviousZone", panelRect, font, "<", new Vector2(0.01f, 0.42f), new Vector2(0.07f, 0.58f));
        Button next = CreateArrowButton("NextZone", panelRect, font, ">", new Vector2(0.93f, 0.42f), new Vector2(0.99f, 0.58f));

        var minimap = panelRect.gameObject.AddComponent<MinimapPanel_UI>();
        var mso = new SerializedObject(minimap);
        mso.FindProperty("mapImage").objectReferenceValue = mapImage;
        mso.FindProperty("mapFitter").objectReferenceValue = fitter;
        mso.FindProperty("fogImage").objectReferenceValue = fog;
        mso.FindProperty("iconLayer").objectReferenceValue = icons;
        mso.FindProperty("playerMarker").objectReferenceValue = player;
        mso.FindProperty("checkpointIconTemplate").objectReferenceValue = iconTemplate;
        mso.FindProperty("zoneTitle").objectReferenceValue = title;
        mso.FindProperty("pageText").objectReferenceValue = pageText;
        mso.FindProperty("emptyMessage").objectReferenceValue = empty;
        mso.FindProperty("previousButton").objectReferenceValue = previous;
        mso.FindProperty("nextButton").objectReferenceValue = next;

        SerializedProperty zonesProp = mso.FindProperty("zones");
        MapZoneData[] zones = AssetDatabase.FindAssets("t:MapZoneData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MapZoneData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(z => z != null).OrderBy(z => z.sceneName).ToArray();
        zonesProp.arraySize = zones.Length;
        for (int i = 0; i < zones.Length; i++) zonesProp.GetArrayElementAtIndex(i).objectReferenceValue = zones[i];
        mso.ApplyModifiedPropertiesWithoutUndo();

        ApplyTwoPageLayout(minimap);
        panelRect.gameObject.SetActive(false);

        // Botón de pestaña: copia del de Log, a su derecha.
        GameObject buttonObject = Instantiate(logButton.gameObject, logButton.transform.parent);
        Undo.RegisterCreatedObjectUndo(buttonObject, "Crear pestaña Mapa");
        buttonObject.name = "Map_Button";

        var buttonRect = (RectTransform)buttonObject.transform;
        var logRect = (RectTransform)logButton.transform;
        float step = inventoryButton != null
            ? logRect.anchoredPosition.x - ((RectTransform)inventoryButton.transform).anchoredPosition.x
            : logRect.rect.width * logRect.localScale.x + 30f;
        buttonRect.anchoredPosition = logRect.anchoredPosition + new Vector2(step, 0f);
        buttonRect.SetSiblingIndex(logButton.transform.GetSiblingIndex() + 1);

        var mapButton = buttonObject.GetComponent<Button>();
        mapButton.onClick = new Button.ButtonClickedEvent();
        if (tabIcon != null && buttonObject.TryGetComponent(out Image buttonImage))
        {
            buttonImage.sprite = tabIcon;
            buttonImage.preserveAspect = true;
        }

        so.FindProperty("mapPanel").objectReferenceValue = panelRect.gameObject;
        so.FindProperty("mapButton").objectReferenceValue = mapButton;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(journal.gameObject.scene);
        Selection.activeObject = panelRect.gameObject;

        EditorUtility.DisplayDialog("Minimapa",
            $"Pestaña de mapa creada con {zones.Length} zona(s).\nGuarda Persistent_Scene.", "OK");
    }

    [MenuItem("Blue Impact/Minimapa/Actualizar diseño (mapa + progreso)")]
    private static void UpdateLayoutMenu()
    {
        MinimapPanel_UI minimap = FindFirstObjectByType<MinimapPanel_UI>(FindObjectsInactive.Include);
        if (minimap == null)
        {
            EditorUtility.DisplayDialog("Minimapa", "No encontré el panel del mapa. Abre Persistent_Scene.", "OK");
            return;
        }

        ApplyTwoPageLayout(minimap);
        EditorSceneManager.MarkSceneDirty(minimap.gameObject.scene);
        EditorUtility.DisplayDialog("Minimapa", "Listo: mapa en la hoja izquierda y progreso en la derecha.\nGuarda Persistent_Scene.", "OK");
    }

    // Hoja izquierda: mapa. Hoja derecha: progreso de la zona.
    private static void ApplyTwoPageLayout(MinimapPanel_UI minimap)
    {
        var so = new SerializedObject(minimap);
        RectTransform panel = (RectTransform)minimap.transform;

        T Get<T>(string field) where T : Object => so.FindProperty(field).objectReferenceValue as T;

        var title = Get<TextMeshProUGUI>("zoneTitle");
        var mapImage = Get<RawImage>("mapImage");
        var page = Get<TextMeshProUGUI>("pageText");
        var empty = Get<TextMeshProUGUI>("emptyMessage");
        var previous = Get<Button>("previousButton");
        var next = Get<Button>("nextButton");

        RectTransform mapArea = mapImage != null ? (RectTransform)mapImage.transform.parent : null;

        Undo.RecordObjects(new Object[] { panel, minimap }, "Diseño del mapa");
        if (mapArea != null) { Undo.RecordObject(mapArea, "Diseño del mapa"); SetAnchors(mapArea, new Vector2(0.02f, 0.08f), new Vector2(0.47f, 0.86f)); }
        if (title != null) { Undo.RecordObject(title.rectTransform, "Diseño del mapa"); SetAnchors(title.rectTransform, new Vector2(0.09f, 0.88f), new Vector2(0.4f, 0.98f)); }
        if (previous != null) { Undo.RecordObject(previous.transform, "Diseño del mapa"); SetAnchors((RectTransform)previous.transform, new Vector2(0.02f, 0.88f), new Vector2(0.08f, 0.98f)); }
        if (next != null) { Undo.RecordObject(next.transform, "Diseño del mapa"); SetAnchors((RectTransform)next.transform, new Vector2(0.41f, 0.88f), new Vector2(0.47f, 0.98f)); }
        if (page != null) { Undo.RecordObject(page.rectTransform, "Diseño del mapa"); SetAnchors(page.rectTransform, new Vector2(0.15f, 0f), new Vector2(0.34f, 0.07f)); }
        if (empty != null) { Undo.RecordObject(empty.rectTransform, "Diseño del mapa"); SetAnchors(empty.rectTransform, new Vector2(0.03f, 0.35f), new Vector2(0.46f, 0.65f)); }

        TMP_FontAsset font = title != null ? title.font : null;

        Transform existing = panel.Find("ProgressPage");
        RectTransform progress = existing != null ? (RectTransform)existing : CreateUI("ProgressPage", panel);
        SetAnchors(progress, new Vector2(0.56f, 0.12f), new Vector2(0.95f, 0.84f));

        TextMeshProUGUI Row(string name, string text, float size, FontStyles style, float yMin, float yMax, TextAlignmentOptions align)
        {
            Transform t = progress.Find(name);
            TextMeshProUGUI tmp = t != null ? t.GetComponent<TextMeshProUGUI>() : CreateText(name, progress, font, text, size, style);
            SetAnchors(tmp.rectTransform, new Vector2(0f, yMin), new Vector2(1f, yMax));
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        Row("Title", "Progreso de la zona", 44, FontStyles.Bold, 0.84f, 1f, TextAlignmentOptions.Center);
        var checkpoints = Row("Checkpoints", "Checkpoints<pos=70%><b>0 / 0</b>", 34, FontStyles.Normal, 0.62f, 0.74f, TextAlignmentOptions.MidlineLeft);
        var points = Row("UpgradePoints", "Puntos de mejora<pos=70%><b>0 / 0</b>", 34, FontStyles.Normal, 0.5f, 0.62f, TextAlignmentOptions.MidlineLeft);
        var skills = Row("Skills", "Habilidades<pos=70%><b>0 / 0</b>", 34, FontStyles.Normal, 0.38f, 0.5f, TextAlignmentOptions.MidlineLeft);
        var completion = Row("Completion", "Zona completada: <b>0%</b>", 38, FontStyles.Normal, 0.12f, 0.26f, TextAlignmentOptions.Center);

        so.FindProperty("checkpointsText").objectReferenceValue = checkpoints;
        so.FindProperty("upgradePointsText").objectReferenceValue = points;
        so.FindProperty("skillsText").objectReferenceValue = skills;
        so.FindProperty("completionText").objectReferenceValue = completion;
        so.ApplyModifiedProperties();
    }

    private static RectTransform CreateUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        Undo.RegisterCreatedObjectUndo(go, "Crear pestaña Mapa");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, TMP_FontAsset font, string text, float size, FontStyles fontStyle)
    {
        RectTransform rect = CreateUI(name, parent);
        var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = fontStyle;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.12f, 0.09f, 0.07f);
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button CreateArrowButton(string name, Transform parent, TMP_FontAsset font, string label, Vector2 min, Vector2 max)
    {
        RectTransform rect = CreateUI(name, parent);
        SetAnchors(rect, min, max);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        var button = rect.gameObject.AddComponent<Button>();
        TextMeshProUGUI text = CreateText("Label", rect, font, label, 64, FontStyles.Bold);
        Stretch(text.rectTransform);
        return button;
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rect) => SetAnchors(rect, Vector2.zero, Vector2.one);

    private static Sprite LoadSprite(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
