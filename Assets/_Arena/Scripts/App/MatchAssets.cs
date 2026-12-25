using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Arena.Data;
using Arena.Gameplay;
using UnityEngine;

namespace Arena.App
{
    /// <summary>
    /// Creates models, effects and projectiles while the loading screen is up,
    /// so nothing is instantiated for the first time during the match.
    /// </summary>
    public sealed class MatchAssets
    {
        private readonly Dictionary<GameObject, Queue<GameObject>> _instances = new Dictionary<GameObject, Queue<GameObject>>();
        private readonly GameplayAssets _gameplayAssets;
        private GameObject _root;

        public MatchAssets(GameplayAssets gameplayAssets) => _gameplayAssets = gameplayAssets;

        /// <summary>Takes one character per player and creates one object per frame.</summary>
        public IEnumerator Load(IReadOnlyList<CharacterData> characters, Action<float> onProgress)
        {
            Release();
            // Everything stays inactive under this object until it is taken.
            _root = new GameObject("Match Assets");
            _root.SetActive(false);

            List<GameObject> prefabs = characters.SelectMany(PrefabsOf).ToList();
            for (int index = 0; index < prefabs.Count; index++)
            {
                if (!_instances.TryGetValue(prefabs[index], out Queue<GameObject> queue))
                    _instances.Add(prefabs[index], queue = new Queue<GameObject>());
                queue.Enqueue(UnityEngine.Object.Instantiate(prefabs[index], _root.transform));

                onProgress((index + 1f) / prefabs.Count);
                yield return null;
            }
        }

        public GameObject Take(GameObject prefab, Transform parent)
        {
            if (!_instances.TryGetValue(prefab, out Queue<GameObject> queue) || queue.Count == 0)
                return UnityEngine.Object.Instantiate(prefab, parent);

            GameObject instance = queue.Dequeue();
            instance.transform.SetParent(parent, false);
            return instance;
        }

        public void Release()
        {
            _instances.Clear();
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
        }

        private IEnumerable<GameObject> PrefabsOf(CharacterData character) =>
            character.AllAbilities
                .SelectMany(ability => ability.AllPrefabs.Append(_gameplayAssets.EffectOf(ability)))
                .Append(character.StatusEffect == null ? null : character.StatusEffect.VfxPrefab)
                .Append(character.StunEffect == null ? null : character.StunEffect.VfxPrefab)
                .Where(prefab => prefab != null)
                .Prepend(_gameplayAssets.ModelOf(character));
    }
}
