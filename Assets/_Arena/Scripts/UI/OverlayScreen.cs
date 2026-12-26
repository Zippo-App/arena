using System;
using System.Globalization;
using Arena.Core;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>What stays over every screen: the invite of a friend and the statistics of the PC.</summary>
    public sealed class OverlayScreen : UiScreen
    {
        private readonly VisualElement _screens;
        private readonly VisualElement _invite;
        private readonly Label _inviteText;
        private readonly Label _statistics;

        /// <param name="screens">The element that holds every screen.</param>
        public OverlayScreen(VisualTreeAsset layout, VisualElement screens, Action<bool> answerInvite) : base(layout, screens)
        {
            _screens = screens;
            _invite = Get<VisualElement>("invite");
            _inviteText = Get<Label>("invite-text");
            _inviteText.enableRichText = false;
            _statistics = Get<Label>("statistics");
            Get<Button>("accept-button").clicked += () => answerInvite(true);
            Get<Button>("decline-button").clicked += () => answerInvite(false);
            ShowInvite(null);
            ShowStatistics(false);
            SetVisible(true);
        }

        /// <param name="friendName">Null to hide the invite.</param>
        public void ShowInvite(string friendName)
        {
            _invite.style.display = friendName == null ? DisplayStyle.None : DisplayStyle.Flex;
            _inviteText.text = $"{friendName} ti invita nella sua lobby.";
        }

        public void ShowStatistics(bool visible)
        {
            _statistics.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _screens.EnableInClassList("with-statistics", visible);
            if (visible) _statistics.text = "Misuro...";
        }

        public void Refresh(PcStatisticsMeasured measured) => _statistics.text = Describe(measured);

        public static string Describe(PcStatisticsMeasured measured) =>
            $"{measured.FramesPerSecond:0} fps\n" +
            $"{Milliseconds(measured.FrameMilliseconds)} (CPU {Milliseconds(measured.CpuMilliseconds)}, GPU {Milliseconds(measured.GpuMilliseconds)})\n" +
            $"CPU {Celsius(measured.CpuCelsius)}\n" +
            $"GPU {Celsius(measured.GpuCelsius)}";

        private static string Milliseconds(float value) => value > 0f ? value.ToString("0.0", CultureInfo.GetCultureInfo("it-IT")) + " ms" : "n.d.";

        private static string Celsius(float? value) => value.HasValue ? $"{value.Value:0} °C" : "n.d.";
    }
}
