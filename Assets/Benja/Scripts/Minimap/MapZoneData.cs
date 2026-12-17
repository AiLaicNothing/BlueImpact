using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Blue Impact/Minimapa/Zona del mapa", fileName = "MapZone_")]
public class MapZoneData : ScriptableObject
{
    [Serializable]
    public class Region
    {
        public CheckpointData checkpoint;
        public Vector3 worldPosition;
        [Min(1f)] public float revealRadius = 30f;

        [Tooltip("Forma libre (X, Z del mundo). Con 3 o más puntos se usa en lugar del círculo. Se edita en la Scene View con la ventana Minimapa abierta.")]
        public List<Vector2> shape = new();

        public bool HasShape => shape != null && shape.Count >= 3;
    }

    [Header("Zona")]
    public string displayName;
    public string sceneName;

    [Header("Imagen (la genera Blue Impact > Minimapa > Capturar zona)")]
    public Texture2D mapTexture;
    public Bounds worldBounds = new(Vector3.zero, new Vector3(100f, 50f, 100f));
    [Tooltip("Giro del mapa (grados en Y) para niveles que no están rectos. Los límites se miden ya girados. Después de cambiarlo: Calcular límites y Capturar imagen.")]
    [Range(-180f, 180f)] public float captureRotation;
    [Tooltip("Altura desde la que se toma la foto. Lo que esté más arriba (techos) no sale. 0 = tope de los límites.")]
    public float captureCeiling;
    [Tooltip("Objetos de la escena cuyo nombre contenga alguna de estas palabras se ocultan al capturar (techos, etc.).")]
    public List<string> hideWhenCapturing = new() { "Ceiling", "Techo", "Roof" };

    [Header("Pisos (niveles con varias alturas: un MapZoneData por piso)")]
    public bool useFloor;
    [Tooltip("Se descubre entero la primera vez que el jugador entra (para pisos o zonas sin checkpoint).")]
    public bool revealOnEnter;
    [Tooltip("Altura del suelo de este piso. Lo que esté más abajo no sale en la foto.")]
    public float floorBottom;
    [Tooltip("Altura del techo de este piso. Lo que esté más arriba no sale en la foto.")]
    public float floorTop = 10f;

    [Tooltip("Bloques que forman este piso (rutas en la jerarquía). Se llena con 'Piso desde la selección'. Vacío = se usa solo la altura.")]
    public List<string> floorObjects = new();
    [HideInInspector] public List<Bounds> floorVolumes = new();

    public bool HasFloorObjects => useFloor && floorObjects.Count > 0;

    public bool InFloor(Vector3 position)
    {
        if (!useFloor) return true;
        if (floorVolumes.Count == 0) return position.y >= floorBottom - 1f && position.y <= floorTop;

        foreach (Bounds volume in floorVolumes)
        {
            Bounds padded = volume;
            padded.Expand(new Vector3(1f, 2f, 1f));
            if (padded.Contains(position)) return true;
        }

        return false;
    }

    public bool InFloor(Bounds bounds) => !useFloor || (bounds.max.y >= floorBottom && bounds.min.y <= floorTop);

    [Header("Cada checkpoint descubierto revela un círculo alrededor suyo")]
    public List<Region> regions = new();

    [Serializable]
    public class UpgradeCollectible
    {
        public Pickup_Data pickup;
        public int points = 1;
    }

    [Header("Coleccionables de la zona (los lee 'Leer checkpoints')")]
    public List<UpgradeCollectible> upgradePickups = new();
    public List<Pickup_Data> skillPickups = new();

    public float Aspect => worldBounds.size.z > 0.01f ? worldBounds.size.x / worldBounds.size.z : 1f;

    public Vector3 ToMap(Vector3 world) => Quaternion.Euler(0f, -captureRotation, 0f) * world;
    public Vector3 ToWorld(Vector3 map) => Quaternion.Euler(0f, captureRotation, 0f) * map;
    public Vector2 ToMap(Vector2 worldXZ)
    {
        Vector3 p = ToMap(new Vector3(worldXZ.x, 0f, worldXZ.y));
        return new Vector2(p.x, p.z);
    }

    public Vector2 WorldToNormalized(Vector3 position)
    {
        position = ToMap(position);
        Vector3 min = worldBounds.min;
        Vector3 size = worldBounds.size;

        return new Vector2((position.x - min.x) / Mathf.Max(0.01f, size.x),
                           (position.z - min.z) / Mathf.Max(0.01f, size.z));
    }

    public bool Contains(Vector3 position)
    {
        position = ToMap(position);
        Vector3 min = worldBounds.min;
        Vector3 max = worldBounds.max;

        if (position.x < min.x || position.x > max.x || position.z < min.z || position.z > max.z) return false;

        return useFloor ? InFloor(position) : position.y >= min.y - 10f && position.y <= max.y + 10f;
    }
}
