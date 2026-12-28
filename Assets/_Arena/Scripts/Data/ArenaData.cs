using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    public enum ArenaPurpose
    {
        Match = 0,
        Training = 1
    }

    [CreateAssetMenu(menuName = "Arena/Arena", fileName = "ARN_Nuova")]
    public sealed class ArenaData : DataDefinition
    {
        [SerializeField] private ArenaPurpose purpose;
        [Tooltip("Nome della scena, senza percorso né estensione.")]
        [SerializeField] private string sceneName;
        [SerializeField, Min(1)] private int maxPlayers = 6;
        [Tooltip("Modalità per cui l'arena è progettata. Vuoto: tutte quelle che ci stanno.")]
        [SerializeField] private List<ModeData> modes = new List<ModeData>();
        [Tooltip("Distanza di ingaggio in metri per cui l'arena è progettata (minima, massima).")]
        [SerializeField] private Vector2 engagementRangeMeters = new Vector2(12, 28);
        [SerializeField] private Sprite thumbnail;
        [SerializeField] private LookData look;

        public ArenaPurpose Purpose => purpose;
        public string SceneName => sceneName;
        public int MaxPlayers => maxPlayers;
        public Vector2 EngagementRangeMeters => engagementRangeMeters;
        public Sprite Thumbnail => thumbnail;
        public LookData Look => look;

        public bool Supports(ModeData mode) =>
            purpose == ArenaPurpose.Match && maxPlayers >= mode.MaxPlayers && (modes.Count == 0 || modes.Contains(mode));

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(!string.IsNullOrWhiteSpace(sceneName), name, "sceneName mancante");
            report.Require(maxPlayers >= 1, name, "maxPlayers deve essere almeno 1");
            report.Require(
                engagementRangeMeters.x > 0 && engagementRangeMeters.y > engagementRangeMeters.x,
                name, "distanza di ingaggio non valida");
            report.Require(look != null, name, "aspetto mancante");
            if (look != null) look.Validate(report);
            report.Require(modes.All(mode => mode != null), name, "modalità mancante nell'elenco");
            report.Expect(thumbnail != null, name, "miniatura mancante");
        }
    }
}
