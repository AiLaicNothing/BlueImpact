#if UNITY_EDITOR
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

/// <summary>
/// Crea el TMP Sprite Asset de 'controller icons.png' bien alineado:
/// - Recorta el espacio vacío de cada icono (el de TMP usaba la celda entera → icono pequeño y con huecos).
/// - Lo apoya en la línea del texto (el de TMP lo centraba en la base → quedaba bajo).
/// - Lo asigna a todos los InputTextFormatter de las escenas abiertas.
/// Menú: BlueImpact → UI → Crear iconos de mando para textos
/// Se puede volver a ejecutar para regenerarlo (por ejemplo, tras cambiar el tamaño).
/// </summary>
public static class ControllerIconsSpriteAssetBuilder
{
    private const string TexturePath = "Assets/fran/interactable objects/narrative icons/controller icons.png";
    private const string AssetPath = "Assets/Benja/Textures/UI/Controls/ControllerIcons_TMP.asset";

    // Tamaño del icono respecto a la altura de las mayúsculas del texto.
    private const float IconScale = 1.45f;
    // Qué parte del icono queda bajo la línea base (0 = apoyado, 0.2 = baja un poco).
    private const float BelowBaseline = 0.18f;
    // Espacio extra a los lados (proporción del ancho).
    private const float SidePadding = 0.08f;

    [MenuItem("BlueImpact/UI/Crear iconos de mando para textos")]
    private static void Build()
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(TexturePath).OfType<Sprite>()
            .OrderBy(s => ExtractIndex(s.name)).ToList();

        if (texture == null || sprites.Count == 0)
        {
            EditorUtility.DisplayDialog("Iconos de mando", "No encontré los sprites de:\n" + TexturePath, "OK");
            return;
        }

        // Píxeles del PNG original para recortar los bordes transparentes.
        var pixelsTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        pixelsTex.LoadImage(File.ReadAllBytes(TexturePath));
        float sx = (float)pixelsTex.width / texture.width;
        float sy = (float)pixelsTex.height / texture.height;

        var asset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
        bool isNew = asset == null;
        if (isNew) asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();

        asset.spriteSheet = texture;
        asset.spriteGlyphTable.Clear();
        asset.spriteCharacterTable.Clear();

        for (int i = 0; i < sprites.Count; i++)
        {
            Sprite s = sprites[i];
            RectInt r = TightRect(pixelsTex, s.rect, sx, sy);

            float w = r.width, h = r.height;
            var glyph = new TMP_SpriteGlyph
            {
                index = (uint)i,
                sprite = s,
                glyphRect = new GlyphRect(r.x, r.y, r.width, r.height),
                metrics = new GlyphMetrics(
                    w, h,
                    w * SidePadding,                 // bearing X
                    h * (1f - BelowBaseline),        // bearing Y (parte sobre la línea)
                    w * (1f + SidePadding * 2f)),    // avance
                scale = IconScale,
                atlasIndex = 0,
            };
            asset.spriteGlyphTable.Add(glyph);

            var character = new TMP_SpriteCharacter(0xFFFE, asset, glyph) { name = s.name };
            asset.spriteCharacterTable.Add(character);
        }

        if (isNew)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.CreateAsset(asset, AssetPath);
        }

        // Material del sprite asset (sub-asset).
        if (asset.material == null)
        {
            var mat = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "ControllerIcons_TMP Material" };
            AssetDatabase.AddObjectToAsset(mat, asset);
            asset.material = mat;
        }
        asset.material.SetTexture(ShaderUtilities.ID_MainTex, texture);

        asset.UpdateLookupTables();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        // Asignar en los InputTextFormatter de las escenas abiertas.
        int assigned = 0;
        foreach (var f in Object.FindObjectsByType<InputTextFormatter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(f);
            var prop = so.FindProperty("_gamepadIcons");
            if (prop == null) continue;
            prop.objectReferenceValue = asset;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(f);
            assigned++;
        }

        Object.DestroyImmediate(pixelsTex);
        EditorGUIUtility.PingObject(asset);
        Debug.Log($"[ControllerIcons] Sprite Asset listo: {AssetPath} ({sprites.Count} iconos). " +
                  $"Asignado en {assigned} InputTextFormatter de las escenas abiertas.", asset);
    }

    private static int ExtractIndex(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }

    // Recorte de los píxeles transparentes dentro de la celda del sprite.
    private static RectInt TightRect(Texture2D px, Rect cell, float sx, float sy)
    {
        int x0 = Mathf.FloorToInt(cell.xMin * sx), x1 = Mathf.CeilToInt(cell.xMax * sx);
        int y0 = Mathf.FloorToInt(cell.yMin * sy), y1 = Mathf.CeilToInt(cell.yMax * sy);
        x1 = Mathf.Min(x1, px.width); y1 = Mathf.Min(y1, px.height);

        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        Color32[] all = px.GetPixels32();

        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                if (all[y * px.width + x].a < 20) continue;
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
            }

        if (maxX < 0) return new RectInt((int)cell.x, (int)cell.y, (int)cell.width, (int)cell.height);

        const int pad = 2;
        minX = Mathf.Max(x0, minX - pad); minY = Mathf.Max(y0, minY - pad);
        maxX = Mathf.Min(x1 - 1, maxX + pad); maxY = Mathf.Min(y1 - 1, maxY + pad);

        // Volver a coordenadas de la textura importada.
        return new RectInt(
            Mathf.RoundToInt(minX / sx), Mathf.RoundToInt(minY / sy),
            Mathf.RoundToInt((maxX - minX + 1) / sx), Mathf.RoundToInt((maxY - minY + 1) / sy));
    }
}
#endif
