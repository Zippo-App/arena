using System.Collections.Generic;
using Arena.Data;
using Arena.Gameplay;
using UnityEngine;

namespace Arena.App
{
    /// <summary>The characters that stand in the arena behind the menus.</summary>
    public sealed class MenuStage
    {
        private readonly GameCatalog _catalog;
        private readonly GameplayAssets _assets;
        private readonly IReadOnlyList<StageSpot> _spots;
        private GameObject _root;

        public MenuStage(GameCatalog catalog, GameplayAssets assets, IReadOnlyList<StageSpot> spots)
        {
            _catalog = catalog;
            _assets = assets;
            _spots = spots;
        }

        public void Show()
        {
            if (_root != null) return;
            _root = new GameObject("Menu Stage");
            Object.DontDestroyOnLoad(_root);
            for (int index = 0; index < _spots.Count && index < _catalog.Characters.Count; index++)
                Object.Instantiate(
                    _assets.ModelOf(_catalog.Characters[index]), _spots[index].Position, _spots[index].Rotation, _root.transform);
        }

        public void Hide()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }
    }
}
