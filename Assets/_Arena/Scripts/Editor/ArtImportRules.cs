using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Applies the import settings of Docs/PIPELINE_ASSET.md to everything under Art/.
    /// Settings are forced only on the first import, so later manual changes are kept.
    /// </summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/_Arena/Art/";
        private static readonly Regex NamePattern =
            new Regex("^(CHR|ANM|ENV|PRP|VFX|POR|ICN|VID|TEX)_[A-Z][A-Za-z0-9]*(_[A-Z][A-Za-z0-9]*)*$");

        private bool IsFirstImport => assetImporter.importSettingsMissing;

        private void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith(ArtRoot) || AssetDatabase.IsValidFolder(assetPath)) return;

            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            if (!NamePattern.IsMatch(fileName))
                Debug.LogWarning($"[Arena] Nome non conforme: {assetPath}. Formato: CATEGORIA_Soggetto_Parte, senza versione.");
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtRoot) || !IsFirstImport) return;

            var importer = (ModelImporter)assetImporter;
            string fileName = Path.GetFileName(assetPath);
            bool isAnimation = fileName.StartsWith("ANM_");
            bool isCharacter = fileName.StartsWith("CHR_");

            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = isCharacter || isAnimation
                ? ModelImporterAnimationType.Human
                : ModelImporterAnimationType.None;
            importer.importAnimation = isAnimation;
            importer.materialImportMode = isAnimation
                ? ModelImporterMaterialImportMode.None
                : ModelImporterMaterialImportMode.ImportStandard;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot) || !IsFirstImport) return;

            var importer = (TextureImporter)assetImporter;
            string fileName = Path.GetFileNameWithoutExtension(assetPath);

            if (fileName.StartsWith("POR_") || fileName.StartsWith("ICN_"))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.mipmapEnabled = false;
            }
            else if (fileName.EndsWith("_Normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (fileName.EndsWith("_Metallic") || fileName.EndsWith("_Roughness") || fileName.EndsWith("_Mask"))
            {
                importer.sRGBTexture = false;
            }
        }
    }
}
