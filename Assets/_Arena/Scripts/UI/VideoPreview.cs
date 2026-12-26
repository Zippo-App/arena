using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace Arena.UI
{
    /// <summary>Plays a muted clip in a loop inside an element of the interface.</summary>
    public sealed class VideoPreview : IDisposable
    {
        private const int Width = 1280;
        private const int Height = 720;

        private readonly VisualElement _surface;
        private readonly RenderTexture _texture;
        private readonly VideoPlayer _player;

        public VideoPreview(VisualElement surface)
        {
            _surface = surface;
            _texture = new RenderTexture(Width, Height, 0);
            _player = new GameObject("Roster Preview").AddComponent<VideoPlayer>();
            _player.source = VideoSource.Url;
            _player.playOnAwake = false;
            _player.isLooping = true;
            _player.audioOutputMode = VideoAudioOutputMode.None;
            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.aspectRatio = VideoAspectRatio.FitInside;
            _player.targetTexture = _texture;
        }

        /// <summary>Returns false when there is no video to show.</summary>
        public bool Play(string path)
        {
            Stop();
            if (path == null) return false;

            _player.url = path;
            _player.Play();
            _surface.style.backgroundImage = Background.FromRenderTexture(_texture);
            return true;
        }

        public void Stop()
        {
            _player.Stop();
            _player.url = "";
            _surface.style.backgroundImage = StyleKeyword.None;
            // Otherwise the next clip would start on the last frame of this one.
            _texture.Release();
        }

        public void Dispose()
        {
            if (_player != null) UnityEngine.Object.Destroy(_player.gameObject);
            _texture.Release();
            UnityEngine.Object.Destroy(_texture);
        }
    }
}
