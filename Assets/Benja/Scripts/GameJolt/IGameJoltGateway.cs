using System;

public interface IGameJoltGateway
{
    bool IsAvailable { get; }
    bool HasSignedInUser { get; }
    string UserName { get; }

    void UnlockTrophy(int trophyId, Action<bool> done);
    void SubmitScore(int tableId, int value, string text, string guestName, Action<bool> done);
}
