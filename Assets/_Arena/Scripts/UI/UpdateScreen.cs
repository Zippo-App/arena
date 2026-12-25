using System;
using Arena.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>What the player reads while the game updates itself, in the same column as the home menu.</summary>
    public sealed class UpdateScreen : UiScreen
    {
        private const float BytesPerMegabyte = 1024f * 1024f;

        private readonly Label _status;
        private readonly Label _detail;
        private readonly VisualElement _track;
        private readonly VisualElement _fill;
        private readonly Button _skipButton;

        public UpdateScreen(VisualTreeAsset layout, VisualElement parent, Action skip) : base(layout, parent)
        {
            _status = Get<Label>("update-status");
            _detail = Get<Label>("update-detail");
            _track = Get<VisualElement>("update-track");
            _fill = Get<VisualElement>("update-fill");
            _skipButton = Get<Button>("skip-button");
            _skipButton.clicked += skip;
            Refresh(new UpdateProgressed(UpdatePhase.Checking));
        }

        public void Refresh(UpdateProgressed progress)
        {
            float share = progress.TotalBytes > 0 ? Mathf.Clamp01((float)progress.ReceivedBytes / progress.TotalBytes) : 0f;
            bool isDownloading = progress.Phase == UpdatePhase.Downloading;
            _track.visible = progress.Phase != UpdatePhase.Checking;
            _fill.style.width = Length.Percent(isDownloading ? share * 100f : 100f);
            _skipButton.visible = isDownloading;
            _status.text = DescribeStatus(progress);
            _detail.text = isDownloading
                ? $"{progress.ReceivedBytes / BytesPerMegabyte:0} di {progress.TotalBytes / BytesPerMegabyte:0} MB, {Mathf.FloorToInt(share * 100f)}%"
                : progress.Phase == UpdatePhase.Restarting ? "Il gioco si chiude e si riapre da solo tra pochi secondi." : "";
        }

        /// <summary>The line that the home screen shows afterwards. Empty when there is nothing to say.</summary>
        public static string Describe(UpdateOutcome outcome, string version)
        {
            switch (outcome)
            {
                case UpdateOutcome.Updated: return $"Gioco aggiornato alla versione {version}.";
                case UpdateOutcome.CheckFailed: return "Aggiornamenti non controllati: il servizio non risponde.";
                case UpdateOutcome.Failed: return "Aggiornamento non riuscito. Chiudi le altre finestre del gioco e riaprilo per riprovare.";
                case UpdateOutcome.FolderProtected: return "C'è una versione nuova, ma il gioco non può scrivere nella sua cartella. Spostala, per esempio in Documenti.";
                default: return "";
            }
        }

        private static string DescribeStatus(UpdateProgressed progress)
        {
            switch (progress.Phase)
            {
                case UpdatePhase.Downloading: return $"Scarico la versione {progress.Version}";
                case UpdatePhase.Preparing: return $"Preparo la versione {progress.Version}";
                case UpdatePhase.Restarting: return "Aggiornamento pronto";
                default: return "Cerco aggiornamenti";
            }
        }
    }
}
