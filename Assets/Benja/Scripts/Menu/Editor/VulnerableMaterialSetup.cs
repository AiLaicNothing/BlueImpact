#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Asigna el material de "vulnerable" (BrokenArmorMaterial) a todos los prefabs de enemigos
/// que no tengan uno. Así todos los enemigos lo muestran al quedar aturdidos o expuestos.
/// Menú: BlueImpact → Enemigos → Asignar material de vulnerable a todos
/// </summary>
public static class VulnerableMaterialSetup
{
    private const string MaterialName = "BrokenArmorMaterial";

    [MenuItem("BlueImpact/Enemigos/Asignar material de vulnerable a todos")]
    private static void Assign()
    {
        Material mat = FindMaterial();
        if (mat == null)
        {
            EditorUtility.DisplayDialog("Material de vulnerable",
                $"No encontré un material llamado '{MaterialName}' en el proyecto.", "OK");
            return;
        }

        int changed = 0, skipped = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.StartsWith("Assets/")) continue;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            EnemyBase[] enemies = prefab.GetComponentsInChildren<EnemyBase>(true);
            if (enemies.Length == 0) continue;

            bool dirty = false;
            foreach (EnemyBase enemy in enemies)
            {
                var so = new SerializedObject(enemy);
                SerializedProperty prop = so.FindProperty("brokenMat");
                if (prop == null) continue;

                if (prop.objectReferenceValue != null) { skipped++; continue; }

                prop.objectReferenceValue = mat;
                so.ApplyModifiedPropertiesWithoutUndo();
                dirty = true;
                changed++;
            }

            if (dirty)
            {
                EditorUtility.SetDirty(prefab);
                PrefabUtility.SavePrefabAsset(prefab);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[VulnerableMaterial] Asignado '{mat.name}' a {changed} enemigos. " +
                  $"{skipped} ya tenían uno propio y no se tocaron.", mat);
        EditorUtility.DisplayDialog("Material de vulnerable",
            $"Asignado a {changed} enemigos.\n{skipped} ya tenían su propio material y se dejaron igual.", "OK");
    }

    private static Material FindMaterial()
    {
        foreach (string guid in AssetDatabase.FindAssets(MaterialName + " t:Material"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && m.name == MaterialName) return m;
        }
        return null;
    }
}
#endif
