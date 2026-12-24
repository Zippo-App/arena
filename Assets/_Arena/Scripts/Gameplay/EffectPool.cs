using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Reuses projectiles and area signals instead of creating them during the match.</summary>
    public sealed class EffectPool
    {
        private readonly Func<GameObject, Transform, GameObject> _create;
        private readonly Transform _parent;
        private readonly Dictionary<GameObject, Stack<GameObject>> _free = new Dictionary<GameObject, Stack<GameObject>>();

        public EffectPool(Func<GameObject, Transform, GameObject> create, Transform parent)
        {
            _create = create;
            _parent = parent;
        }

        public GameObject Take(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            GameObject instance = _free.TryGetValue(prefab, out Stack<GameObject> free) && free.Count > 0
                ? free.Pop()
                : _create(prefab, _parent);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);
            return instance;
        }

        public void Return(GameObject prefab, GameObject instance)
        {
            instance.SetActive(false);
            if (!_free.TryGetValue(prefab, out Stack<GameObject> free)) _free.Add(prefab, free = new Stack<GameObject>());
            free.Push(instance);
        }
    }
}
