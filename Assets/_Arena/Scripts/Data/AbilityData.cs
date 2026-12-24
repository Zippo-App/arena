using System.Collections.Generic;
using Arena.Core;
using UnityEngine;
using UnityEngine.Video;

namespace Arena.Data
{
    [CreateAssetMenu(menuName = "Arena/Personaggi/Abilità", fileName = "ABL_Personaggio_Nuova")]
    public sealed class AbilityData : DataDefinition
    {
        [SerializeField] private CombatInput input;
        [SerializeField, TextArea] private string description;

        [Tooltip("Effetti e proiettili da caricare prima che il match inizi.")]
        [SerializeField] private List<GameObject> preloadPrefabs = new List<GameObject>();

        [Header("Roster")]
        [SerializeField] private Sprite icon;
        [SerializeField] private VideoClip preview;

        public CombatInput Input => input;
        public string Description => description;
        public IReadOnlyList<GameObject> PreloadPrefabs => preloadPrefabs;
        public Sprite Icon => icon;
        public VideoClip Preview => preview;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Expect(!string.IsNullOrWhiteSpace(description), name, "descrizione da scrivere");
            report.Expect(preview != null, name, "video anteprima mancante");
        }
    }
}
