using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class LocalRankingEntry
{
    public string playerName;
    public int value;
    public string character;
    public string date;
    public string runId;
}

public class LocalRanking
{
    private readonly Dictionary<ScoreTable, BinarySearchTree<int, LocalRankingEntry>> trees =
        new Dictionary<ScoreTable, BinarySearchTree<int, LocalRankingEntry>>();

    public LocalRanking(GameJoltProgress progress)
    {
        foreach (ScoreTable table in Enum.GetValues(typeof(ScoreTable)))
            trees[table] = new BinarySearchTree<int, LocalRankingEntry>();

        if (progress == null) return;
        Rebuild(ScoreTable.TiempoJugado, progress.localTimeRuns);
        Rebuild(ScoreTable.EnemigosDerrotados, progress.localKillRuns);
    }

    private void Rebuild(ScoreTable table, List<LocalRankingEntry> entries)
    {
        if (entries == null) return;
        foreach (LocalRankingEntry entry in entries)
            if (entry != null) trees[table].Insert(entry.value, entry);
    }

    public void Add(ScoreTable table, LocalRankingEntry entry)
    {
        if (entry == null) return;
        trees[table].Insert(entry.value, entry);
    }

    public List<LocalRankingEntry> Top(ScoreTable table, int limit)
    {
        try
        {
            return trees[table].Take(limit, descending: true);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Ranking] No se pudo leer el ranking local: {e.Message}");
            return new List<LocalRankingEntry>();
        }
    }

    public int Count(ScoreTable table) => trees[table].Count;
}
