using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.App
{
    /// <summary>Keeps one arena scene loaded next to the boot scene.</summary>
    public sealed class ArenaSceneLoader
    {
        private readonly Action<string> _onLoaded;
        private bool _busy;

        /// <summary>The callback receives the name of each scene that is ready to be seen.</summary>
        public ArenaSceneLoader(Action<string> onLoaded) => _onLoaded = onLoaded;

        /// <summary>The loaded arena. Not valid if the last load failed.</summary>
        public Scene Current { get; private set; }

        /// <summary>Requests run one at a time, because Unity cannot cancel a scene load.</summary>
        public IEnumerator Load(string sceneName, Action<float> onProgress)
        {
            while (_busy) yield return null;
            _busy = true;

            if (Current.IsValid()) yield return SceneManager.UnloadSceneAsync(Current);
            Current = default;

            AsyncOperation loading = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (loading == null)
            {
                Debug.LogError($"[Arena] Scena '{sceneName}' non trovata: aggiungila in File > Build Profiles > Scene List.");
                _busy = false;
                yield break;
            }

            while (!loading.isDone)
            {
                onProgress(loading.progress);
                yield return null;
            }

            Current = SceneManager.GetSceneByName(sceneName);
            // Fog and ambient light come from the active scene.
            SceneManager.SetActiveScene(Current);
            _onLoaded(sceneName);
            _busy = false;
        }
    }
}
