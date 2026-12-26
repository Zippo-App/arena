using Arena.Core;

namespace Arena.UI
{
    /// <summary>What the player reads about friends.</summary>
    public static class FriendsMessages
    {
        public static string Describe(FriendsResult result)
        {
            switch (result)
            {
                case FriendsResult.RequestSent: return "Richiesta inviata.";
                case FriendsResult.InviteSent: return "Invito inviato.";
                case FriendsResult.NameChanged: return "Nome cambiato. Il numero può essere diverso da prima.";
                case FriendsResult.InvalidName:
                    return $"Il nome ha da {PlayerName.MinLength} a {PlayerName.MaxLength} caratteri: lettere, numeri, - e _.";
                case FriendsResult.IncompleteName: return "Scrivi il nome completo, con # e il numero. Per esempio Zippo#12345.";
                case FriendsResult.PlayerNotFound: return "Nessun giocatore con questo nome.";
                case FriendsResult.AlreadyFriends: return "Siete già amici, o la richiesta è già partita.";
                case FriendsResult.ThatIsYou: return "Questo è il tuo nome.";
                case FriendsResult.FriendAway: return "In questo momento non può ricevere l'invito.";
                case FriendsResult.NoOpenRoom: return "La lobby non è ancora in linea. Riprova quando vedi il codice stanza.";
                case FriendsResult.TooMany: return "Troppe richieste. Aspetta un momento e riprova.";
                case FriendsResult.NotConnected: return "Amici non in linea. Puoi sempre usare il codice stanza.";
                default: return "Operazione non riuscita. Riprova, oppure usa il codice stanza.";
            }
        }

        public static string Describe(FriendActivity activity)
        {
            switch (activity)
            {
                case FriendActivity.Menu: return "In linea";
                case FriendActivity.Lobby: return "In una lobby";
                case FriendActivity.Match: return "In partita";
                default: return "Non in linea";
            }
        }
    }
}
