using System;
using UnityEngine;

public class PluginGameJoltGateway : IGameJoltGateway
{
    private GameJolt.API.GameJoltAPI api;

    private GameJolt.API.GameJoltAPI Api
    {
        get
        {
            if (api == null) api = UnityEngine.Object.FindAnyObjectByType<GameJolt.API.GameJoltAPI>();
            return api;
        }
    }

    public bool IsAvailable => Api != null;

    public bool HasSignedInUser
    {
        get
        {
            try { return Api != null && Api.HasSignedInUser; }
            catch (Exception e) { Debug.LogWarning($"[GameJolt] No se pudo leer la sesión: {e.Message}"); return false; }
        }
    }

    public string UserName
    {
        get
        {
            try { return HasSignedInUser ? Api.CurrentUser.Name : string.Empty; }
            catch (Exception) { return string.Empty; }
        }
    }

    public void UnlockTrophy(int trophyId, Action<bool> done)
    {
        try
        {
            GameJolt.API.Trophies.TryUnlock(trophyId, result =>
                SafeInvoke(done, result != GameJolt.API.TryUnlockResult.Failure));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameJolt] Error al desbloquear el trofeo {trophyId}: {e.Message}");
            SafeInvoke(done, false);
        }
    }

    public void SubmitScore(int tableId, int value, string text, string guestName, Action<bool> done)
    {
        try
        {
            if (HasSignedInUser)
                GameJolt.API.Scores.Add(value, text, tableId, "", ok => SafeInvoke(done, ok));
            else
                GameJolt.API.Scores.Add(value, text, guestName, tableId, "", ok => SafeInvoke(done, ok));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameJolt] Error al enviar el puntaje a la tabla {tableId}: {e.Message}");
            SafeInvoke(done, false);
        }
    }

    private static void SafeInvoke(Action<bool> callback, bool value)
    {
        try { callback?.Invoke(value); }
        catch (Exception e) { Debug.LogWarning($"[GameJolt] Error en el callback: {e.Message}"); }
    }
}
