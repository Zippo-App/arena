using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>A match format. Free-for-all is a mode with one player per team.</summary>
    [CreateAssetMenu(menuName = "Arena/Modalità", fileName = "MOD_Nuova")]
    public sealed class ModeData : DataDefinition
    {
        [Tooltip("Ordine nella finestra Gioca.")]
        [SerializeField] private int menuOrder;
        [SerializeField, Min(2)] private int teamCount = 2;
        [SerializeField, Min(1)] private int playersPerTeam = 1;
        [Tooltip("Giocatori necessari per avviare il match.")]
        [SerializeField, Min(2)] private int minPlayers = 2;

        [Tooltip("Durata minima della schermata che rivela i personaggi, anche se il caricamento è più veloce.")]
        [SerializeField, Min(0)] private float loadingRevealSeconds = 3;

        [Tooltip("Conto alla rovescia prima di poter agire, mentre la camera presenta il personaggio.")]
        [SerializeField, Min(0)] private float introSeconds = 3;

        [Header("Stato allo spawn")]
        [SerializeField, Min(0)] private float startingFatigue;
        [SerializeField, Range(0, 100)] private float startingUltimatePercent;

        public int MenuOrder => menuOrder;
        public int TeamCount => teamCount;
        public int PlayersPerTeam => playersPerTeam;
        public int MinPlayers => minPlayers;
        public int MaxPlayers => teamCount * playersPerTeam;
        public float LoadingRevealSeconds => loadingRevealSeconds;
        public float IntroSeconds => introSeconds;
        public float StartingFatigue => startingFatigue;
        public float StartingUltimatePercent => startingUltimatePercent;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(teamCount >= 2, name, "servono almeno 2 squadre");
            report.Require(playersPerTeam >= 1, name, "serve almeno 1 giocatore per squadra");
            report.Require(minPlayers >= 2 && minPlayers <= MaxPlayers, name, $"minPlayers deve stare tra 2 e {MaxPlayers}");
        }
    }
}
