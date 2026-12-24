using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Arena.EditorTools
{
    /// <summary>
    /// Applies the desktop project configuration. Safe to run more than once.
    /// </summary>
    public static class ProjectSetup
    {
        private const string RenderingFolder = "Assets/_Arena/Rendering";
        private const string RendererPath = RenderingFolder + "/URP_Desktop_Renderer.asset";
        private const string PipelinePath = RenderingFolder + "/URP_Desktop.asset";
        private const string PostProcessDataPath =
            "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        [MenuItem("Arena/Configura progetto desktop")]
        public static void Configure()
        {
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            else
                Debug.LogError("[Arena] Modulo Windows Build Support mancante: aggiungilo da Unity Hub.");

            PlayerSettings.productName = "Arena 2.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";

            AssignRenderPipeline(GetOrCreatePipeline());
            AssetDatabase.SaveAssets();
            Debug.Log("[Arena] Progetto desktop configurato.");
        }

        private static UniversalRenderPipelineAsset GetOrCreatePipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline != null) return pipeline;

            Directory.CreateDirectory(RenderingFolder);
            AssetDatabase.Refresh();

            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            AssetDatabase.CreateAsset(renderer, RendererPath);

            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
            return pipeline;
        }

        private static void AssignRenderPipeline(RenderPipelineAsset pipeline)
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;

            int currentLevel = QualitySettings.GetQualityLevel();
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(currentLevel, false);
        }
    }
}
