using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Applies the import settings of Docs/PIPELINE_ASSET.md to everything under Art/ and Audio/.
    /// Settings are forced only on the first import, so later manual changes are kept. The
    /// exceptions are the settings that code and data depend on.
    /// </summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/_Arena/Art/";
        private const string AudioRoot = "Assets/_Arena/Audio/";
        private const string InterfaceRoot = "Assets/_Arena/UI/Textures/";
        private static readonly Regex NamePattern =
            new Regex("^(CHR|ANM|ENV|PRP|VFX|POR|ICN|VID|TEX|SFX|MUS)_[A-Z][A-Za-z0-9]*(_[A-Z0-9][A-Za-z0-9]*)*$");

        /// <summary>Standing still, sitting, walking and running in every direction.</summary>
        private static readonly Regex LoopPattern = new Regex("_(Idle|Tired|Run[A-Z]{1,2}|Sit[A-Z][a-z]+|Walk)$");

        private bool IsFirstImport => assetImporter.importSettingsMissing;

        private void OnPreprocessAsset()
        {
            bool isContent = assetPath.StartsWith(ArtRoot) || assetPath.StartsWith(AudioRoot);
            if (!isContent || AssetDatabase.IsValidFolder(assetPath)) return;

            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            if (!NamePattern.IsMatch(fileName))
                Debug.LogWarning($"[Arena] Nome non conforme: {assetPath}. Formato: CATEGORIA_Soggetto_Parte, senza versione.");
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;

            var importer = (ModelImporter)assetImporter;
            string fileName = Path.GetFileName(assetPath);
            bool isAnimation = fileName.StartsWith("ANM_");
            bool isCharacter = fileName.StartsWith("CHR_");
            bool isEffect = fileName.StartsWith("VFX_");
            // Characters share one skeleton and find the bones by path, so these settings can not change.
            if (!isCharacter && !isAnimation && !isEffect && !IsFirstImport) return;

            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = isCharacter || isAnimation
                ? ModelImporterAnimationType.Generic
                : ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importAnimation = isAnimation;
            // Particle systems read the mesh while the game runs.
            importer.isReadable = isEffect;
            // Materials are made by hand, next to the model.
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            // Keeps the same path for the bones in the models and in the clips.
            importer.preserveHierarchy = true;
        }

        /// <summary>One clip per file, named after the file.</summary>
        private void OnPreprocessAnimation()
        {
            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            if (!assetPath.StartsWith(ArtRoot) || !fileName.StartsWith("ANM_")) return;

            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = fileName;
                clip.loopTime = LoopPattern.IsMatch(fileName);
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioRoot) || !IsFirstImport) return;

            var importer = (AudioImporter)assetImporter;
            bool isMusic = Path.GetFileName(assetPath).StartsWith("MUS_");
            AudioImporterSampleSettings sample = importer.defaultSampleSettings;
            sample.compressionFormat = AudioCompressionFormat.Vorbis;
            // Effects must start at once. Music is long, and its layers must be ready together.
            sample.loadType = isMusic ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            sample.quality = isMusic ? 0.7f : 0.8f;
            importer.defaultSampleSettings = sample;
        }

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(InterfaceRoot) && IsFirstImport)
            {
                // Thin lines and cut corners lose their edges when compressed.
                var picture = (TextureImporter)assetImporter;
                picture.mipmapEnabled = false;
                picture.textureCompression = TextureImporterCompression.Uncompressed;
                picture.alphaIsTransparency = true;
                return;
            }

            if (!assetPath.StartsWith(ArtRoot)) return;

            var importer = (TextureImporter)assetImporter;
            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            // The data refer to these pictures as sprites.
            bool isSprite = fileName.StartsWith("POR_") || fileName.StartsWith("ICN_");
            if (!isSprite && !IsFirstImport) return;

            if (isSprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                // Icons are shown much smaller than they are drawn.
                importer.mipmapEnabled = fileName.StartsWith("ICN_");
            }
            else if (fileName.EndsWith("_Normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (fileName.EndsWith("_Metallic") || fileName.EndsWith("_Roughness") || fileName.EndsWith("_Mask")
                || fileName.EndsWith("_Occlusion") || fileName.EndsWith("_Height"))
            {
                importer.sRGBTexture = false;
            }
        }
    }
}
