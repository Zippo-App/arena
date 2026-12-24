using System.Collections.Generic;
using System.IO;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEditor;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Validates every data asset and every link in the project. From the command line:
    /// Unity -batchmode -quit -projectPath . -executeMethod Arena.EditorTools.DataValidator.ValidateFromCommandLine
    /// </summary>
    public static class DataValidator
    {
        [MenuItem("Arena/Valida dati")]
        public static void ValidateFromMenu() => Log(ValidateAll());

        public static void ValidateFromCommandLine()
        {
            ValidationReport report = ValidateAll();
            Log(report);
            if (!report.IsValid) EditorApplication.Exit(1);
        }

        public static ValidationReport ValidateAll()
        {
            var report = new ValidationReport();
            List<DataDefinition> definitions = AssetDatabase.FindAssets("t:" + nameof(DataDefinition))
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<DataDefinition>)
                .Where(definition => definition != null)
                .ToList();

            report.Require(definitions.OfType<GameCatalog>().Any(), "Progetto", "nessun GameCatalog trovato");
            foreach (DataDefinition definition in definitions) definition.Validate(report);

            foreach (ArenaData arena in definitions.OfType<ArenaData>())
                report.Expect(IsInBuild(arena.SceneName), arena.name, $"scena '{arena.SceneName}' non presente in Build Profiles");

            foreach (var duplicate in definitions.GroupBy(definition => (definition.GetType(), definition.Id)).Where(group => group.Count() > 1))
                report.Error("Progetto", $"id '{duplicate.Key.Id}' usato da {string.Join(", ", duplicate.Select(item => item.name))}");

            ReferenceValidator.Validate(report);
            return report;
        }

        private static bool IsInBuild(string sceneName) =>
            EditorBuildSettings.scenes.Any(scene => scene.enabled && Path.GetFileNameWithoutExtension(scene.path) == sceneName);

        private static void Log(ValidationReport report)
        {
            foreach (string error in report.Errors) Debug.LogError("[Arena] " + error);
            foreach (string warning in report.Warnings) Debug.LogWarning("[Arena] " + warning);
            Debug.Log($"[Arena] Validazione dati: {report.Errors.Count} errori, {report.Warnings.Count} contenuti da completare.");
        }
    }
}
