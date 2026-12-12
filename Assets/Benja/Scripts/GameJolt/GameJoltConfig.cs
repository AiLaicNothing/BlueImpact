using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "GameJoltConfig", menuName = "BlueImpact/GameJolt/Config")]
public class GameJoltConfig : ScriptableObject
{
    public const string ResourcePath = "GameJoltConfig";

    [Serializable]
    public struct TrophyEntry
    {
        public TrophyKey key;
        public int gameJoltId;
    }

    [Serializable]
    public struct TableEntry
    {
        public ScoreTable table;
        public int gameJoltId;
    }

    [Header("Prefab del plugin (Plugins/GameJolt/Prefabs/GameJoltAPI)")]
    public GameObject gameJoltPrefab;

    [Header("IDs de GameJolt")]
    public List<TrophyEntry> trophies = new List<TrophyEntry>();
    public List<TableEntry> tables = new List<TableEntry>();

    [Header("Reglas")]
    [Tooltip("Escena del menú principal (no cuenta tiempo ni reinicia la partida).")]
    public string menuSceneName = "Menu";
    [Tooltip("Al cargar esta escena se considera terminado el tutorial.")]
    public string sceneAfterTutorial = "Zone_01_MerchantZone";
    [Tooltip("Puzzles distintos que hay que resolver para 'Mente maestra'.")]
    [Min(1)] public int puzzlesRequired = 3;
    [Tooltip("Nombre usado al enviar puntajes sin sesión iniciada.")]
    public string guestName = "Invitado";
    [Tooltip("Abrir la ventana de inicio de sesión al entrar al menú si no hay sesión.")]
    public bool showSignInOnMenu = true;
    [Tooltip("Segundos entre reintentos cuando falla la red.")]
    [Min(1f)] public float retryDelay = 5f;
    [Tooltip("Enviar el ranking de enemigos cada X enemigos derrotados (0 = solo al terminar el juego).")]
    [Min(0)] public int submitKillsEvery = 5;
    [Tooltip("Segundos de espera entre envíos con el botón Submit Scores.")]
    [Min(0f)] public float submitCooldown = 5f;
    [Tooltip("Enviar el tiempo jugado cada X segundos de juego (0 = solo al volver al menú o terminar).")]
    [Min(0f)] public float submitTimeEvery = 60f;
    public bool debugLogs = true;

    public bool TryGetTrophyId(TrophyKey key, out int id)
    {
        int index = trophies.FindIndex(t => t.key == key);
        id = index >= 0 ? trophies[index].gameJoltId : 0;
        return id > 0;
    }

    public bool TryGetTableId(ScoreTable table, out int id)
    {
        int index = tables.FindIndex(t => t.table == table);
        id = index >= 0 ? tables[index].gameJoltId : 0;
        return id > 0;
    }

    public int[] AllTableIds() => tables.FindAll(t => t.gameJoltId > 0).ConvertAll(t => t.gameJoltId).ToArray();
}
