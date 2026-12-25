using System;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>Where the game looks for a newer version of itself.</summary>
    [CreateAssetMenu(menuName = "Arena/Aggiornamenti", fileName = "UPD_Default")]
    public sealed class UpdateData : DataDefinition
    {
        private const string VersionMark = "{0}";

        [SerializeField] private bool isEnabled = true;
        [Tooltip("Indirizzo GitHub che descrive l'ultima release pubblicata.")]
        [SerializeField] private string latestReleaseUrl;
        [Tooltip("Nome dello zip nella release. {0} è la versione: è il nome che scrive Arena > Crea build Windows.")]
        [SerializeField] private string fileNameFormat = "Arena2.0-v{0}-Windows.zip";
        [Tooltip("Oltre questo tempo si entra nel gioco senza controllare.")]
        [SerializeField, Range(2, 30)] private int checkSeconds = 6;
        [Tooltip("Lo scaricamento si ferma se per questo tempo non arriva nulla.")]
        [SerializeField, Range(5, 120)] private int stallSeconds = 20;

        public bool IsEnabled => isEnabled;
        public string LatestReleaseUrl => latestReleaseUrl;
        public int CheckSeconds => checkSeconds;
        public int StallSeconds => stallSeconds;

        public string FileNameOf(string version) => string.Format(fileNameFormat, version);

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(
                Uri.TryCreate(latestReleaseUrl, UriKind.Absolute, out Uri address) && address.Scheme == Uri.UriSchemeHttps,
                name, "l'indirizzo degli aggiornamenti deve iniziare con https");
            report.Require(fileNameFormat.Contains(VersionMark), name, $"il nome dello zip deve contenere {VersionMark}");
        }
    }
}
