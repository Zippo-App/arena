using System.Collections.Generic;
using Arena.Data;
using Arena.Gameplay;
using UnityEngine;

namespace Arena.App
{
    /// <summary>The characters in the arena behind the menus: drawn from the roster, all different, new ones every time.</summary>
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
            var undrawn = new List<CharacterData>(_catalog.Characters);
            foreach (StageSpot spot in _spots)
            {
                if (undrawn.Count == 0) return;
                int drawn = Random.Range(0, undrawn.Count);
                Place(undrawn[drawn], spot);
                undrawn.RemoveAt(drawn);
            }
        }

        public void Hide()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }

        private void Place(CharacterData character, StageSpot spot)
        {
            GameObject model = Object.Instantiate(_assets.ModelOf(character), spot.Position, spot.Rotation, _root.transform);
            model.transform.localScale = Vector3.one * spot.Scale;
            if (spot.Clip != null && model.TryGetComponent(out FighterAnimation animation)) animation.Loop(spot.Clip);
        }
    }
}
