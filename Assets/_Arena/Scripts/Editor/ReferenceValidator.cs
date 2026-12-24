using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Arena.Core;
using UnityEditor;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Checks that every link written in prefabs, scenes, data and materials leads to something that exists.
    /// A broken link gives no message in Unity until the game uses it.
    /// </summary>
    public static class ReferenceValidator
    {
        private const string Root = "Assets/_Arena/";
        private static readonly string[] Extensions = { ".prefab", ".unity", ".asset", ".mat" };
        private static readonly Regex Link = new Regex(@"\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: \d\}");

        public static void Validate(ValidationReport report)
        {
            var contents = new Dictionary<string, Dictionary<long, string>>();
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith(Root) || !Extensions.Contains(Path.GetExtension(path))) continue;

                IEnumerable<(string id, string guid)> links = Link.Matches(File.ReadAllText(path)).Cast<Match>()
                    .Select(match => (match.Groups[1].Value, match.Groups[2].Value)).Distinct();
                foreach ((string id, string guid) in links) Check(Path.GetFileName(path), long.Parse(id), guid, contents, report);
            }
        }

        private static void Check(string source, long id, string guid,
            Dictionary<string, Dictionary<long, string>> contents, ValidationReport report)
        {
            string target = AssetDatabase.GUIDToAssetPath(guid);
            // Files of Unity and of its packages are not ours to check.
            if (!target.StartsWith(Root) || target.EndsWith(".unity")) return;

            if (!contents.TryGetValue(guid, out Dictionary<long, string> objects))
                contents[guid] = objects = ObjectsIn(target);
            if (objects.ContainsKey(id)) return;

            string found = string.Join(", ", objects.Take(8).Select(item => $"{item.Value} {item.Key}"));
            report.Error(source, $"collegamento interrotto verso {Path.GetFileName(target)}, oggetto {id}. Presenti: {found}");
        }

        private static Dictionary<long, string> ObjectsIn(string path)
        {
            var objects = new Dictionary<long, string>();
            foreach (Object item in AssetDatabase.LoadAllAssetsAtPath(path))
                if (item != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string _, out long id))
                    objects[id] = $"{item.GetType().Name} {item.name}";
            return objects;
        }
    }
}
