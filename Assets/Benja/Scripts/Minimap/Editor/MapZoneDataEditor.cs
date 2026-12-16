using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MapZoneData))]
public class MapZoneDataEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var zone = (MapZoneData)target;

        EditorGUILayout.HelpBox(
            "Las formas se editan en la Scene View (con esta zona seleccionada). " +
            "No escribas los puntos de Shape a mano: usa 'Usar forma'.",
            MessageType.Info);

        MinimapTools.DrawRegionList(zone);

        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    // OnSceneGUI no se llama para assets (ScriptableObject), por eso se engancha a la Scene View.
    private void OnEnable() => SceneView.duringSceneGui += DrawScene;
    private void OnDisable() => SceneView.duringSceneGui -= DrawScene;

    private void DrawScene(SceneView view)
    {
        var zone = target as MapZoneData;
        if (zone == null) return;

        // Si la ventana Minimapa ya la está dibujando, no duplicar los controles.
        if (MinimapTools.IsEditing(zone)) return;

        Handles.color = new Color(1f, 0.75f, 0.2f, 0.9f);
        Handles.DrawWireCube(zone.worldBounds.center, zone.worldBounds.size);

        MinimapTools.DrawRegionHandles(zone);
    }
}
