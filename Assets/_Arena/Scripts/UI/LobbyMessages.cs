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
                case LobbyResult.InvalidCode: return $"Il codice ha almeno {RoomCode.MinLength} caratteri, solo lettere e numeri.";
                case LobbyResult.RoomNotFound: return "Nessuna lobby con questo codice.";
                case LobbyResult.OnlineUnavailable: return "I servizi online non rispondono a questo progetto.";
                case LobbyResult.ConnectionFailed: return "Connessione non riuscita. Controlla internet, VPN e antivirus, poi riprova.";
                case LobbyResult.HostUnreachable: return "Chi ospita non risponde. Fagli aprire un'altra stanza e usa il nuovo codice.";
                case LobbyResult.CodeExpired: return "Il codice non funziona più. Per far entrare altri, esci e apri un'altra stanza.";
                case LobbyResult.RoomClosed: return "La lobby è stata chiusa.";
                case LobbyResult.VersionMismatch: return "Avete due versioni diverse del gioco.";
                case LobbyResult.MatchInProgress: return "In questa lobby il match è già iniziato.";
                default:
                    Debug.LogWarning($"[Arena] Comando della lobby rifiutato: {reason}");
                    return "Operazione non disponibile in questo momento.";
            }
        }
    }
}
