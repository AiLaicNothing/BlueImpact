using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class GameJoltProgress
{
    [Serializable]
    public struct PendingScore
    {
        public ScoreTable table;
        public int value;
        public string text;
    }

    public List<TrophyKey> unlocked = new List<TrophyKey>();
    public List<TrophyKey> pendingTrophies = new List<TrophyKey>();
    public List<PendingScore> pendingScores = new List<PendingScore>();
    public List<string> solvedPuzzles = new List<string>();

    public List<LocalRankingEntry> localTimeRuns = new List<LocalRankingEntry>();
    public List<LocalRankingEntry> localKillRuns = new List<LocalRankingEntry>();

    public float runTime;
    public int runKills;
    public bool runFinished;
    public string runId;

    private static string FilePath => Path.Combine(Application.persistentDataPath, "gamejolt_progress.json");

    public static GameJoltProgress Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new GameJoltProgress();
            string json = File.ReadAllText(FilePath);
            GameJoltProgress data = JsonUtility.FromJson<GameJoltProgress>(json);
            return data ?? new GameJoltProgress();
        }
        catch (IOException e)
        {
            Debug.LogWarning($"[GameJolt] No se pudo leer el progreso: {e.Message}");
        }
        catch (ArgumentException e)
        {
            Debug.LogWarning($"[GameJolt] Progreso dañado, se empieza de cero: {e.Message}");
        }
        catch (UnauthorizedAccessException e)
        {
            Debug.LogWarning($"[GameJolt] Sin permiso para leer el progreso: {e.Message}");
        }
        return new GameJoltProgress();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(this, true));
        }
        catch (IOException e)
        {
            Debug.LogWarning($"[GameJolt] No se pudo guardar el progreso: {e.Message}");
        }
        catch (UnauthorizedAccessException e)
        {
            Debug.LogWarning($"[GameJolt] Sin permiso para guardar el progreso: {e.Message}");
        }
    }

    public void ResetRun()
    {
        runTime = 0f;
        runKills = 0;
        runFinished = false;
        runId = Guid.NewGuid().ToString("N");
    }
}
