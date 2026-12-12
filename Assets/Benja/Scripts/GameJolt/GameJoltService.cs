using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameJoltService : MonoBehaviour
{
    public static GameJoltService Instance { get; private set; }

    public static event Action<TrophyKey> OnTrophyEarned;

    public struct UnlockRecord
    {
        public TrophyKey key;
        public DateTime time;
    }

    private const int HistoryLimit = 20;
    private const float SaveInterval = 5f;
    private const float PollInterval = 2f;

    private GameJoltConfig config;
    private IGameJoltGateway gateway;
    private GameJoltProgress progress;
    private LocalRanking localRanking;

    private readonly Queue<GameJoltRequest> queue = new Queue<GameJoltRequest>();
    private readonly LinkedList<UnlockRecord> history = new LinkedList<UnlockRecord>();
    private readonly HashSet<TrophyKey> earned = new HashSet<TrophyKey>();

    private bool sending;
    private float nextSendTime;
    private float nextSaveTime;
    private float nextPollTime;
    private bool dirty;
    private bool wasSignedIn;
    private bool runInitialized;
    private bool signInShown;
    private float nextManualSubmit;
    private bool warnedNoPlugin;
    private int lastTimeBucket;

    public IReadOnlyCollection<UnlockRecord> History => history;
    public int PendingCount => queue.Count;
    public bool IsSignedIn => gateway != null && gateway.HasSignedInUser;
    public string UserName => gateway != null ? gateway.UserName : string.Empty;
    public float RunTime => progress != null ? progress.runTime : 0f;
    public int RunKills => progress != null ? progress.runKills : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnTrophyEarned = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        GameJoltConfig cfg = Resources.Load<GameJoltConfig>(GameJoltConfig.ResourcePath);
        if (cfg == null)
        {
            Debug.LogWarning("[GameJolt] Falta Resources/GameJoltConfig: GameJolt desactivado.");
            return;
        }

        GameObject go = new GameObject("GameJoltService");
        DontDestroyOnLoad(go);
        go.AddComponent<GameJoltService>().Init(cfg, new PluginGameJoltGateway());
    }

    private void Init(GameJoltConfig cfg, IGameJoltGateway gatewayImpl)
    {
        Instance = this;
        config = cfg;
        gateway = gatewayImpl;

        SpawnPluginIfMissing();

        progress = GameJoltProgress.Load();
        localRanking = new LocalRanking(progress);
        foreach (TrophyKey key in progress.unlocked) earned.Add(key);
        foreach (TrophyKey key in progress.pendingTrophies)
        {
            earned.Add(key);
            EnqueueTrophy(key);
        }
        progress.pendingScores.RemoveAll(s => s.value <= 0);
        foreach (GameJoltProgress.PendingScore score in progress.pendingScores)
            EnqueueScore(score.table, score.value, score.text);

        EnemyBase.AnyEnemyDied += HandleEnemyDied;
        EnemyBase.AnyEnemyStaggered += HandleEnemyStaggered;
        PuzzleReceiver.AnyPuzzleSolved += HandlePuzzleSolved;
        Ending_Cinematic.OnEndingStarted += HandleEnding;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void SpawnPluginIfMissing()
    {
        if (gateway.IsAvailable) return;
        if (config.gameJoltPrefab == null)
        {
            Debug.LogWarning("[GameJolt] GameJoltConfig no tiene el prefab GameJoltAPI asignado.");
            return;
        }

        try
        {
            Instantiate(config.gameJoltPrefab).name = config.gameJoltPrefab.name;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameJolt] No se pudo crear el prefab del plugin: {e.Message}");
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        EnemyBase.AnyEnemyDied -= HandleEnemyDied;
        EnemyBase.AnyEnemyStaggered -= HandleEnemyStaggered;
        PuzzleReceiver.AnyPuzzleSolved -= HandlePuzzleSolved;
        Ending_Cinematic.OnEndingStarted -= HandleEnding;
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        progress?.Save();
        Instance = null;
    }

    private void OnApplicationQuit() => progress?.Save();

    private void Update()
    {
        if (progress == null) return;

        TrackRunTime();
        DetectSignIn();
        PollConditions();
        ProcessQueue();

        if (dirty && Time.unscaledTime >= nextSaveTime)
        {
            dirty = false;
            nextSaveTime = Time.unscaledTime + SaveInterval;
            progress.Save();
        }
    }

    private void TrackRunTime()
    {
        if (!runInitialized || progress.runFinished) return;

        PlayerSpawn_Manager spawn = PlayerSpawn_Manager.Instance;
        if (spawn == null || spawn.CurrentPlayerControl == null) return;

        progress.runTime += Time.deltaTime;
        dirty = true;

        if (config.submitTimeEvery <= 0f) return;
        int bucket = Mathf.FloorToInt(progress.runTime / config.submitTimeEvery);
        if (bucket > lastTimeBucket)
        {
            lastTimeBucket = bucket;
            SubmitPlayTime();
        }
    }

    private void SubmitPlayTime()
    {
        int seconds = Mathf.RoundToInt(progress.runTime);
        AddScore(ScoreTable.TiempoJugado, seconds, FormatTime(seconds));
    }

    private int TimeBucket() => config.submitTimeEvery > 0f ? Mathf.FloorToInt(progress.runTime / config.submitTimeEvery) : 0;

    private void DetectSignIn()
    {
        bool signed = gateway.HasSignedInUser;
        if (signed && !wasSignedIn) Earn(TrophyKey.Bienvenido);
        wasSignedIn = signed;
    }

    private void PollConditions()
    {
        if (Time.unscaledTime < nextPollTime) return;
        nextPollTime = Time.unscaledTime + PollInterval;

        try
        {
            Checkpoints_Manager checkpoints = Checkpoints_Manager.Instance;
            GameDatabase database = GameDatabase.Instance;
            if (checkpoints == null || database == null || database.allCheckpointsData == null) return;

            int total = database.allCheckpointsData.FindAll(c => c != null).Count;
            int found = checkpoints.GetDiscoveredCheckpoints().Count;
            if (total > 0 && found >= total) Earn(TrophyKey.Explorador);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameJolt] No se pudieron revisar los checkpoints: {e.Message}");
        }
    }

    private const float RequestTimeout = 15f;

    private GameJoltRequest inFlight;
    private float inFlightDeadline;

    private void ProcessQueue()
    {
        if (sending && Time.unscaledTime > inFlightDeadline)
        {
            Log($"Sin respuesta, se reintenta: {inFlight?.Description}");
            sending = false;
            RequeueAtBack(inFlight);
            inFlight = null;
        }

        if (sending || queue.Count == 0 || Time.unscaledTime < nextSendTime) return;
        if (!gateway.IsAvailable)
        {
            if (!warnedNoPlugin) Log("No hay plugin de GameJolt en escena: las peticiones esperan en la cola.");
            warnedNoPlugin = true;
            return;
        }

        bool signed = gateway.HasSignedInUser;

        int guard = queue.Count;
        while (guard-- > 0 && queue.Peek().RequiresUser && !signed)
            queue.Enqueue(queue.Dequeue());

        GameJoltRequest request = queue.Peek();
        if (request.RequiresUser && !signed)
        {
            nextSendTime = Time.unscaledTime + 1f;
            return;
        }

        sending = true;
        inFlight = request;
        inFlightDeadline = Time.unscaledTime + RequestTimeout;
        Log($"Enviando: {request.Description}");

        request.Send(gateway, success =>
        {
            if (inFlight != request) return;
            sending = false;
            inFlight = null;
            Log(success ? $"OK: {request.Description}" : $"Falló (intento {request.Attempts}): {request.Description}");

            if (success)
            {
                if (queue.Count > 0 && queue.Peek() == request) queue.Dequeue();
                Confirm(request);
            }
            else
            {
                RequeueAtBack(request);
                nextSendTime = Time.unscaledTime + config.retryDelay;
            }
        });
    }

    private void RequeueAtBack(GameJoltRequest request)
    {
        if (request == null || queue.Count == 0 || queue.Peek() != request) return;
        queue.Enqueue(queue.Dequeue());
    }

    private void Confirm(GameJoltRequest request)
    {
        switch (request)
        {
            case TrophyRequest trophy:
                progress.pendingTrophies.Remove(trophy.Key);
                if (!progress.unlocked.Contains(trophy.Key)) progress.unlocked.Add(trophy.Key);
                break;

            case ScoreRequest score:
                int index = progress.pendingScores.FindIndex(p => p.table == score.Table && p.value == score.Value);
                if (index >= 0) progress.pendingScores.RemoveAt(index);
                break;
        }

        progress.Save();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        try
        {
            if (scene.name == config.menuSceneName)
            {
                if (runInitialized && !progress.runFinished) SubmitPlayTime();
                runInitialized = false;
                TryShowSignInOnMenu();
                return;
            }

            if (!runInitialized)
            {
                runInitialized = true;
                if (!SaveLoadManager.canLoad || progress.runFinished)
                {
                    progress.ResetRun();
                    dirty = true;
                }
                lastTimeBucket = TimeBucket();
            }

            if (scene.name == config.sceneAfterTutorial) Earn(TrophyKey.Aprendiz);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameJolt] Error al procesar la escena {scene.name}: {e.Message}");
        }
    }

    private void HandleEnemyDied(EnemyBase enemy)
    {
        if (enemy == null) return;

        if (runInitialized && !progress.runFinished)
        {
            progress.runKills++;
            dirty = true;

            if (config.submitKillsEvery > 0 && progress.runKills % config.submitKillsEvery == 0)
                AddScore(ScoreTable.EnemigosDerrotados, progress.runKills, $"{progress.runKills} enemigos");
        }

        Earn(TrophyKey.PrimeraSangre);

        switch (enemy)
        {
            case Miniboss_LavaGolem _: Earn(TrophyKey.CorazonDeMagma); break;
            case Boss_ChimeraGolem _: Earn(TrophyKey.QuimeraCaida); break;
            case Boss_MedusaMorgana _: Earn(TrophyKey.SilencioDeMedusa); break;
        }
    }

    private void HandleEnemyStaggered(EnemyBase enemy) => Earn(TrophyKey.Rompeguardias);

    private void HandlePuzzleSolved(PuzzleReceiver puzzle)
    {
        if (puzzle == null) return;

        string key = puzzle.gameObject.scene.name + "/" + LevelObjectiveManager.PathOf(puzzle.transform);
        if (!progress.solvedPuzzles.Contains(key))
        {
            progress.solvedPuzzles.Add(key);
            dirty = true;
        }

        if (progress.solvedPuzzles.Count >= config.puzzlesRequired) Earn(TrophyKey.MenteMaestra);
    }

    private void HandleEnding(EndingType ending)
    {
        Earn(TrophyKey.BlueImpact);

        if (progress.runFinished) return;
        progress.runFinished = true;

        int seconds = Mathf.Max(1, Mathf.RoundToInt(progress.runTime));
        AddScore(ScoreTable.TiempoJugado, seconds, FormatTime(seconds));
        AddScore(ScoreTable.EnemigosDerrotados, progress.runKills, $"{progress.runKills} enemigos");
        AddLocalRun(seconds, progress.runKills);
        progress.Save();
    }

    public bool CanSubmitNow => progress != null && runInitialized && Time.unscaledTime >= nextManualSubmit;

    public bool SubmitCurrentRun()
    {
        if (!CanSubmitNow)
        {
            Log($"No se puede enviar ahora (partida iniciada: {runInitialized}).");
            return false;
        }
        Log($"Envío manual: {FormatTime(Mathf.RoundToInt(progress.runTime))}, {progress.runKills} enemigos.");
        nextManualSubmit = Time.unscaledTime + config.submitCooldown;

        int seconds = Mathf.Max(1, Mathf.RoundToInt(progress.runTime));
        AddScore(ScoreTable.TiempoJugado, seconds, FormatTime(seconds));
        AddScore(ScoreTable.EnemigosDerrotados, progress.runKills, $"{progress.runKills} enemigos");
        AddLocalRun(seconds, progress.runKills);
        progress.Save();
        return true;
    }

    public void Earn(TrophyKey key)
    {
        if (progress == null || earned.Contains(key)) return;
        earned.Add(key);

        progress.pendingTrophies.Add(key);
        EnqueueTrophy(key);

        history.AddFirst(new UnlockRecord { key = key, time = DateTime.Now });
        while (history.Count > HistoryLimit) history.RemoveLast();

        progress.Save();

        try { OnTrophyEarned?.Invoke(key); }
        catch (Exception e) { Debug.LogWarning($"[GameJolt] Error en OnTrophyEarned: {e.Message}"); }
    }

    public bool HasEarned(TrophyKey key) => earned.Contains(key);

    public List<LocalRankingEntry> GetLocalTop(ScoreTable table, int limit) =>
        localRanking != null ? localRanking.Top(table, limit) : new List<LocalRankingEntry>();

    private void AddLocalRun(int seconds, int kills)
    {
        string player = IsSignedIn ? UserName : config.guestName;
        string character = "";
        try
        {
            CharacterInfo info = PlayerSpawn_Manager.Instance != null ? PlayerSpawn_Manager.Instance.GetCharacter() : null;
            if (info != null && info.data != null) character = info.data.characterName;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameJolt] No se pudo leer el personaje: {e.Message}");
        }

        if (string.IsNullOrEmpty(progress.runId)) progress.runId = Guid.NewGuid().ToString("N");
        string date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        LocalRankingEntry timeRun = progress.localTimeRuns.Find(e => e != null && e.runId == progress.runId);
        LocalRankingEntry killRun = progress.localKillRuns.Find(e => e != null && e.runId == progress.runId);

        if (timeRun != null && killRun != null)
        {
            timeRun.value = seconds;
            killRun.value = kills;
            timeRun.date = killRun.date = date;
            localRanking = new LocalRanking(progress);
            return;
        }

        timeRun = new LocalRankingEntry { playerName = player, value = seconds, character = character, date = date, runId = progress.runId };
        killRun = new LocalRankingEntry { playerName = player, value = kills, character = character, date = date, runId = progress.runId };

        progress.localTimeRuns.Add(timeRun);
        progress.localKillRuns.Add(killRun);
        localRanking.Add(ScoreTable.TiempoJugado, timeRun);
        localRanking.Add(ScoreTable.EnemigosDerrotados, killRun);
    }

    private void AddScore(ScoreTable table, int value, string text)
    {
        if (value <= 0) return;
        progress.pendingScores.RemoveAll(s => s.table == table && s.value == value);
        progress.pendingScores.Add(new GameJoltProgress.PendingScore { table = table, value = value, text = text });
        EnqueueScore(table, value, text);
    }

    private void EnqueueTrophy(TrophyKey key)
    {
        if (config.TryGetTrophyId(key, out int id)) queue.Enqueue(new TrophyRequest(key, id));
        else Debug.LogWarning($"[GameJolt] El trofeo {key} no tiene ID en GameJoltConfig.");
    }

    private void EnqueueScore(ScoreTable table, int value, string text)
    {
        if (config.TryGetTableId(table, out int id)) queue.Enqueue(new ScoreRequest(table, id, value, text, config.guestName));
        else Debug.LogWarning($"[GameJolt] La tabla {table} no tiene ID en GameJoltConfig.");
    }

    private void Log(string message)
    {
        if (config != null && config.debugLogs) Debug.Log($"[GameJolt] {message}");
    }

    public static string FormatTime(int totalSeconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(totalSeconds);
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    private GameJolt.UI.GameJoltUI FindUI() => FindAnyObjectByType<GameJolt.UI.GameJoltUI>();

    public void ShowSignIn()
    {
        GameJolt.UI.GameJoltUI ui = FindUI();
        if (ui == null) { Debug.LogWarning("[GameJolt] No hay GameJoltUI en escena."); return; }
        try { ui.ShowSignIn(); }
        catch (Exception e) { Debug.LogWarning($"[GameJolt] No se pudo abrir el inicio de sesión: {e.Message}"); }
    }

    public void ShowTrophies()
    {
        GameJolt.UI.GameJoltUI ui = FindUI();
        if (ui == null) return;
        if (!IsSignedIn) { ShowSignIn(); return; }
        try { ui.ShowTrophies(); }
        catch (Exception e) { Debug.LogWarning($"[GameJolt] No se pudieron abrir los trofeos: {e.Message}"); }
    }

    public void ShowLeaderboards()
    {
        GameJolt.UI.GameJoltUI ui = FindUI();
        if (ui == null) return;
        try
        {
            int[] tables = config.AllTableIds();
            if (tables.Length > 0) ui.ShowLeaderboards(null, tables[0], tables);
            else ui.ShowLeaderboards();
        }
        catch (Exception e) { Debug.LogWarning($"[GameJolt] No se pudieron abrir los rankings: {e.Message}"); }
    }

    public void SignOut()
    {
        try
        {
            GameJolt.API.GameJoltAPI api = FindAnyObjectByType<GameJolt.API.GameJoltAPI>();
            if (api != null && api.HasSignedInUser) api.CurrentUser.SignOut();
        }
        catch (Exception e) { Debug.LogWarning($"[GameJolt] No se pudo cerrar sesión: {e.Message}"); }
    }

    private void TryShowSignInOnMenu()
    {
        if (signInShown || !config.showSignInOnMenu || IsSignedIn) return;
        signInShown = true;
        ShowSignIn();
    }
}
