using System;
using UnityEngine;

[CreateAssetMenu(fileName = "HitSoundSet", menuName = "Blue Impact/Audio/Hit Sound Set")]
public class HitSoundSet : ScriptableObject
{
    [Serializable]
    public class Layer
    {
        public string name = "Capa";
        public AudioClip[] clips;
        public Vector2 pitch = new Vector2(0.95f, 1.05f);
        public Vector2 volume = new Vector2(0.8f, 1f);
        [Tooltip("Retraso en segundos reales respecto al golpe.")]
        public float delay;
        public bool onNormal = true;
        public bool onHeavy = true;
        public bool onKill = true;
    }

    [Tooltip("Personaje que usa este set. Vacío = set por defecto.")]
    public CharacterInfo character;

    public Layer[] layers;

    [Header("Variación por peso del golpe")]
    [Tooltip("Multiplicador de pitch para golpe normal / aturdido / final.")]
    public Vector3 weightPitch = new Vector3(1f, 0.92f, 0.85f);
    [Tooltip("Multiplicador de volumen para golpe normal / aturdido / final.")]
    public Vector3 weightVolume = new Vector3(0.85f, 1f, 1.1f);

    [Header("Mezcla")]
    [Range(0f, 1f)] public float spatialBlend = 0.5f;
    public float minDistance = 4f;
    public float maxDistance = 30f;
    [Tooltip("Máximo de golpes que suenan en la misma ventana (áreas que pegan a varios).")]
    public int maxHitsPerWindow = 3;
    public float window = 0.05f;
    [Range(0f, 1f)] public float extraHitVolume = 0.5f;
}
