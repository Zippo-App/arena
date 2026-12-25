using System;
using System.Linq;
using Arena.Data;
using UnityEngine;

namespace Arena.Updates
{
    /// <summary>A published version of the game that can be downloaded and verified.</summary>
    public sealed class Release
    {
        private const string HashPrefix = "sha256:";
        private const int HashLength = 64;

        private Release(GameVersion version, string url, long size, string hash)
        {
            Version = version;
            Url = url;
            Size = size;
            Hash = hash;
        }

        public GameVersion Version { get; }
        public string Url { get; }
        public long Size { get; }
        /// <summary>SHA-256 of the file, in lowercase hexadecimal.</summary>
        public string Hash { get; }

        /// <summary>
        /// Reads the answer of GitHub. Null when the release has no usable file: the name of the zip must hold
        /// the version of the release, so a wrong build never replaces the game.
        /// </summary>
        public static Release Parse(string json, UpdateData data)
        {
            Answer answer;
            try
            {
                answer = JsonUtility.FromJson<Answer>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (answer?.assets == null || !GameVersion.TryParse(answer.tag_name, out GameVersion version)) return null;

            string fileName = data.FileNameOf(version.ToString());
            Asset file = answer.assets.FirstOrDefault(asset => asset.name == fileName);
            if (file == null || file.size <= 0 || !IsSecure(file.browser_download_url)) return null;
            string digest = file.digest ?? "";
            if (!digest.StartsWith(HashPrefix, StringComparison.Ordinal) || digest.Length != HashPrefix.Length + HashLength) return null;
            return new Release(version, file.browser_download_url, file.size, digest.Substring(HashPrefix.Length).ToLowerInvariant());
        }

        private static bool IsSecure(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out Uri address) && address.Scheme == Uri.UriSchemeHttps;

        // The names are those of GitHub.
        [Serializable]
        private sealed class Answer
        {
            public string tag_name;
            public Asset[] assets;
        }

        [Serializable]
        private sealed class Asset
        {
            public string name;
            public string digest;
            public string browser_download_url;
            public long size;
        }
    }
}
