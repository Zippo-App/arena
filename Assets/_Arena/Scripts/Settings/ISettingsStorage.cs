using System;
using System.IO;
using UnityEngine;

namespace Arena.Settings
{
    public interface ISettingsStorage
    {
        /// <summary>Null when nothing has been saved yet.</summary>
        string Read();
        void Write(string content);
        /// <summary>Puts the saved file aside, so an unreadable one is never overwritten.</summary>
        void SetAside();
    }

    public sealed class FileSettingsStorage : ISettingsStorage
    {
        private readonly string _path;

        public FileSettingsStorage(string path) => _path = path;

        public string Read()
        {
            try
            {
                return File.Exists(_path) ? File.ReadAllText(_path) : null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Arena] Impostazioni non leggibili: {error.Message}");
                return null;
            }
        }

        public void Write(string content)
        {
            string temporaryPath = _path + ".tmp";
            try
            {
                // Written in full before replacing the old file, so a crash cannot leave half a file.
                File.WriteAllText(temporaryPath, content);
                if (File.Exists(_path)) File.Replace(temporaryPath, _path, null);
                else File.Move(temporaryPath, _path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Arena] Impostazioni non salvate: {error.Message}");
            }
        }

        public void SetAside()
        {
            try
            {
                File.Copy(_path, _path + ".bak", true);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Arena] Copia delle impostazioni non riuscita: {error.Message}");
            }
        }
    }
}
