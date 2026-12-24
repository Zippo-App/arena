using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The navigation column and the mode window that opens to its right.</summary>
    public sealed class HomeScreen : UiScreen
    {
        private readonly VisualElement _modeWindow;
        private readonly Label _notice;

        public HomeScreen(VisualTreeAsset layout, VisualElement parent, GameCatalog catalog, ILobbyService lobby)
            : base(layout, parent)
        {
            _modeWindow = Get<VisualElement>("mode-window");
            _notice = Get<Label>("notice");

            Get<Button>("play-button").clicked += () => OpenModes(!_modeWindow.visible);
            Get<Button>("training-button").clicked += () => ShowNotice("L'area di addestramento arriva nello Step 6.");
            Get<Button>("roster-button").clicked += () => ShowNotice("Il Roster arriva nello Step 3.");
            Get<Button>("settings-button").clicked += () => ShowNotice("Le Impostazioni arrivano nello Step 3.");

            VisualElement list = Get<VisualElement>("mode-list");
            foreach (ModeData mode in catalog.Modes.OrderBy(mode => mode.MenuOrder))
            {
                ArenaData arena = catalog.Arenas.First(candidate => candidate.Supports(mode));
                var button = new Button(() => lobby.CreateRoom(mode.Id, arena.Id)) { text = mode.DisplayName };
                button.AddToClassList("mode-button");
                list.Add(button);
            }
            Reset();
        }

        public void Reset()
        {
            OpenModes(false);
            _notice.text = "";
        }

        private void OpenModes(bool open)
        {
            _modeWindow.visible = open;
            _notice.text = "";
        }

        private void ShowNotice(string message)
        {
            OpenModes(false);
            _notice.text = message;
        }
    }
}
