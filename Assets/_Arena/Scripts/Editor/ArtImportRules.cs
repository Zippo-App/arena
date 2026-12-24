using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Applies the import settings of Docs/PIPELINE_ASSET.md to everything under Art/.
    /// Settings are forced only on the first import, so later manual changes are kept. The
    /// exceptions are the settings that code and data depend on.
    /// </summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/_Arena/Art/";
        private const string InterfaceRoot = "Assets/_Arena/UI/Textures/";
        private static readonly Regex NamePattern =
            new Regex("^(CHR|ANM|ENV|PRP|VFX|POR|ICN|VID|TEX)_[A-Z][A-Za-z0-9]*(_[A-Z][A-Za-z0-9]*)*$");

        private bool IsFirstImport => assetImporter.importSettingsMissing;

        /// <summary>To raise when a rule changes: Unity then imports the files again by itself.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith(ArtRoot) || AssetDatabase.IsValidFolder(assetPath)) return;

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
                clip.loopTime = fileName.EndsWith("_Idle") || fileName.EndsWith("_Run");
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            bool isInterface = assetPath.StartsWith(InterfaceRoot);
            if (!isInterface && !assetPath.StartsWith(ArtRoot)) return;

            var importer = (TextureImporter)assetImporter;
            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            // The data refer to these pictures as sprites.
            bool isSprite = fileName.StartsWith("POR_") || fileName.StartsWith("ICN_");
            // A .meta with only the guid makes Unity import the picture as a cubemap, which nothing here uses.
            bool isCubemap = importer.textureShape != TextureImporterShape.Texture2D;
            if (!isSprite && !isCubemap && !IsFirstImport) return;

            if (isCubemap || IsFirstImport) ApplyDefaults(importer);

            if (isInterface)
            {
                // Thin lines and cut corners lose their edges when compressed.
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                return;
            }

            if (isSprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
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

        private static void ApplyDefaults(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.ToNearest;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}
