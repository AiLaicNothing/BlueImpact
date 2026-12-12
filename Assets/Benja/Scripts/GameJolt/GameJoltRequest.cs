using System;

public abstract class GameJoltRequest
{
    public int Attempts { get; private set; }

    public abstract bool RequiresUser { get; }
    public abstract string Description { get; }

    public void Send(IGameJoltGateway gateway, Action<bool> done)
    {
        Attempts++;
        SendInternal(gateway, done);
    }

    protected abstract void SendInternal(IGameJoltGateway gateway, Action<bool> done);
}

public class TrophyRequest : GameJoltRequest
{
    public TrophyKey Key { get; }
    public int TrophyId { get; }

    public TrophyRequest(TrophyKey key, int trophyId)
    {
        Key = key;
        TrophyId = trophyId;
    }

    public override bool RequiresUser => true;
    public override string Description => $"Trofeo {Key} ({TrophyId})";

    protected override void SendInternal(IGameJoltGateway gateway, Action<bool> done)
        => gateway.UnlockTrophy(TrophyId, done);
}

public class ScoreRequest : GameJoltRequest
{
    public ScoreTable Table { get; }
    public int TableId { get; }
    public int Value { get; }
    public string Text { get; }
    private readonly string guestName;

    public ScoreRequest(ScoreTable table, int tableId, int value, string text, string guestName)
    {
        Table = table;
        TableId = tableId;
        Value = value;
        Text = text;
        this.guestName = guestName;
    }

    public override bool RequiresUser => false;
    public override string Description => $"Puntaje {Table}: {Text}";

    protected override void SendInternal(IGameJoltGateway gateway, Action<bool> done)
        => gateway.SubmitScore(TableId, Value, Text, guestName, done);
}
