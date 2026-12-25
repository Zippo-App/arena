using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Arena.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Arena.EditorTools
{
    /// <summary>
    /// Creates the Windows game and a zip ready for a GitHub release. From the command line:
    /// Unity -batchmode -quit -projectPath . -executeMethod Arena.EditorTools.BuildCommand.BuildFromCommandLine
    /// </summary>
    public static class BuildCommand
    {
        private const string BuildsFolder = "Builds";
        private const string GameFolder = BuildsFolder + "/Windows";
        private const string GameFile = "Arena2.0.exe";
        /// <summary>Unity gives this name to the folders with debug data, which are not part of the game.</summary>
        private const string DebugFolderMark = "DoNotShip";

        [MenuItem("Arena/Crea build Windows")]
        public static void BuildFromMenu()
        {
            string result = Build();
            if (result != null) EditorUtility.RevealInFinder(result);
        }

        public static void BuildFromCommandLine()
        {
            if (Build() == null) EditorApplication.Exit(1);
        }

        /// <summary>Returns the path of the zip, or of the game if only the zip failed. Null without a game.</summary>
        private static string Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                Debug.LogError("[Arena] Modulo Windows Build Support mancante: aggiungilo da Unity Hub.");
                return null;
            }

            ValidationReport data = DataValidator.ValidateAll();
            foreach (string error in data.Errors) Debug.LogError("[Arena] " + error);
            if (!data.IsValid) return null;

            // Files of an older build would end up in the zip.
            if (Directory.Exists(GameFolder)) Directory.Delete(GameFolder, true);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = $"{GameFolder}/{GameFile}",
                targetGroup = BuildTargetGroup.Standalone,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Arena] Build non riuscita: {report.summary.totalErrors} errori.");
                return null;
            }

            string minutes = $"{report.summary.totalTime.TotalMinutes:0.0} minuti";
            string zip = $"{BuildsFolder}/Arena2.0-v{PlayerSettings.bundleVersion}-Windows.zip";
            if (!TryCompress(GameFolder, zip))
            {
                Debug.LogWarning($"[Arena] Build pronta in {minutes}, ma senza zip: comprimi a mano la cartella {GameFolder}.");
                return $"{GameFolder}/{GameFile}";
            }
            Debug.Log($"[Arena] Build pronta in {minutes}: {zip}, {new FileInfo(zip).Length / 1048576} MB.");
            return zip;
        }

        /// <summary>
        /// Uses the tar program of Windows, which also writes zip files, because the compression classes
        /// of .NET are not available to every editor configuration. The file gets its name only when it is
        /// complete, so nobody can open or send half of it.
        /// </summary>
        private static bool TryCompress(string folder, string zip)
        {
            string unfinished = Path.ChangeExtension(zip, null) + "-in-corso.zip";
            try
            {
                File.Delete(zip);
                File.Delete(unfinished);
                // Listed one by one: with "." every path would start with "./", which Windows Explorer can refuse.
                string names = string.Join(" ", new DirectoryInfo(folder).GetFileSystemInfos()
                    .Where(item => !item.Name.Contains(DebugFolderMark))
                    .Select(item => $"\"{item.Name}\""));
                var start = new ProcessStartInfo(
                    Path.Combine(Environment.SystemDirectory, "tar.exe"),
                    $"-a -c -f \"{Path.GetFullPath(unfinished)}\" -C \"{Path.GetFullPath(folder)}\" {names}")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process process = Process.Start(start))
                {
                    process.WaitForExit();
                    if (process.ExitCode != 0) return false;
                }
                File.Move(unfinished, zip);
                return true;
            }
            catch (Exception exception) when (exception is Win32Exception || exception is IOException)
            {
                return false;
            }
        }
    }
}
