using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    [CreateAssetMenu(menuName = "Arena/Interfaccia", fileName = "UI_Assets")]
    public sealed class UiAssets : ScriptableObject
    {
        [SerializeField] private ThemeStyleSheet theme;
        [SerializeField] private StyleSheet styles;
        [SerializeField] private Vector2Int referenceResolution = new Vector2Int(1920, 1080);
        [SerializeField] private VisualTreeAsset home;
        [SerializeField] private VisualTreeAsset roster;
        [SerializeField] private VisualTreeAsset settings;
        [SerializeField] private VisualTreeAsset lobby;
        [SerializeField] private VisualTreeAsset loading;
        [SerializeField] private VisualTreeAsset match;
        [SerializeField] private VisualTreeAsset friends;
        [SerializeField] private VisualTreeAsset overlay;

        public ThemeStyleSheet Theme => theme;
        public StyleSheet Styles => styles;
        public Vector2Int ReferenceResolution => referenceResolution;
        public VisualTreeAsset Home => home;
        public VisualTreeAsset Roster => roster;
        public VisualTreeAsset Settings => settings;
        public VisualTreeAsset Lobby => lobby;
        public VisualTreeAsset Loading => loading;
        public VisualTreeAsset Match => match;
        public VisualTreeAsset Friends => friends;
        public VisualTreeAsset Overlay => overlay;
    }
}
