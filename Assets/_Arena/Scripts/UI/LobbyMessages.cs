using Arena.Core;
using UnityEngine;

namespace Arena.UI
{
    /// <summary>What the player reads when the lobby refuses a command.</summary>
    public static class LobbyMessages
    {
        public static string Describe(LobbyResult reason)
        {
            switch (reason)
            {
                case LobbyResult.RoomFull: return "La stanza è piena.";
                case LobbyResult.HostOnly: return "Solo chi ha creato la stanza può farlo.";
                case LobbyResult.CharacterAlreadyLocked: return "Hai già confermato il personaggio.";
                case LobbyResult.CharacterNotLocked: return "Conferma prima il personaggio.";
                case LobbyResult.AlreadyReady: return "Annulla prima il pronto.";
                case LobbyResult.InvalidCode: return $"Il codice ha {RoomCode.Length} caratteri, solo lettere e numeri.";
                case LobbyResult.RoomNotFound: return "Nessuna lobby con questo codice.";
                case LobbyResult.OnlineUnavailable: return "Il gioco online non è ancora attivo: arriva con lo Step 4B.";
                default:
                    Debug.LogWarning($"[Arena] Comando della lobby rifiutato: {reason}");
                    return "Operazione non disponibile in questo momento.";
            }
        }
    }
}
