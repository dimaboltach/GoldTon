using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GoldTon.Editor
{
    /// <summary>
    /// Import settings for the stage 2 third-party assets (models, textures, audio, icons).
    /// Idempotent: only touches assets whose settings differ.
    /// </summary>
    public static class Stage2AssetImport
    {
        private const string Root = "Assets/ThirdParty";

        public static void Configure()
        {
            try
            {
                int changed = ConfigureInternal();
                Debug.Log($"[Stage2AssetImport] configured, reimported={changed}");
            }
            catch (Exception exception)
            {
                Debug.LogError("[Stage2AssetImport] Failed: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static int ConfigureInternal()
        {
            AssetDatabase.Refresh();
            int changed = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null)
                {
                    continue;
                }

                bool dirty = false;
                // Keep imported material names (leafsGreen, DarkWood, ...): the scene builder remaps them to the pilot palette.
                if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                    dirty = true;
                }

                if (importer.importAnimation)
                {
                    importer.importAnimation = false;
                    dirty = true;
                }

                if (importer.importCameras || importer.importLights)
                {
                    importer.importCameras = false;
                    importer.importLights = false;
                    dirty = true;
                }

                if (importer.meshCompression != ModelImporterMeshCompression.Off)
                {
                    importer.meshCompression = ModelImporterMeshCompression.Off;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    changed++;
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                bool dirty = false;
                if (path.Contains("/GameIcons/png/"))
                {
                    dirty |= Set(importer, !importer.alphaIsTransparency, () => importer.alphaIsTransparency = true);
                    dirty |= Set(importer, importer.mipmapEnabled, () => importer.mipmapEnabled = false);
                    dirty |= Set(importer, importer.maxTextureSize != 128, () => importer.maxTextureSize = 128);
                    dirty |= Set(importer, importer.textureCompression != TextureImporterCompression.Uncompressed, () => importer.textureCompression = TextureImporterCompression.Uncompressed);
                    dirty |= Set(importer, importer.wrapMode != TextureWrapMode.Clamp, () => importer.wrapMode = TextureWrapMode.Clamp);
                    dirty |= Set(importer, !importer.sRGBTexture, () => importer.sRGBTexture = true);
                }
                else if (path.Contains("/KenneyParticles/"))
                {
                    dirty |= Set(importer, !importer.alphaIsTransparency, () => importer.alphaIsTransparency = true);
                    dirty |= Set(importer, importer.wrapMode != TextureWrapMode.Clamp, () => importer.wrapMode = TextureWrapMode.Clamp);
                    dirty |= Set(importer, importer.maxTextureSize != 256, () => importer.maxTextureSize = 256);
                }
                else if (path.Contains("/AmbientCG/"))
                {
                    dirty |= Set(importer, importer.maxTextureSize != 1024, () => importer.maxTextureSize = 1024);
                    dirty |= Set(importer, importer.wrapMode != TextureWrapMode.Repeat, () => importer.wrapMode = TextureWrapMode.Repeat);
                    dirty |= Set(importer, importer.anisoLevel != 4, () => importer.anisoLevel = 4);
                    if (path.EndsWith("_NormalGL.jpg", StringComparison.OrdinalIgnoreCase))
                    {
                        dirty |= Set(importer, importer.textureType != TextureImporterType.NormalMap, () => importer.textureType = TextureImporterType.NormalMap);
                    }
                    else if (path.EndsWith("_Color.jpg", StringComparison.OrdinalIgnoreCase))
                    {
                        dirty |= Set(importer, !importer.sRGBTexture, () => importer.sRGBTexture = true);
                    }
                    else
                    {
                        dirty |= Set(importer, importer.sRGBTexture, () => importer.sRGBTexture = false);
                    }
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    changed++;
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null)
                {
                    continue;
                }

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                AudioClipLoadType loadType = AudioClipLoadType.DecompressOnLoad;
                AudioCompressionFormat format = AudioCompressionFormat.Vorbis;
                float quality = 0.6f;

                if (path.EndsWith("park_ambience_river_loop.wav", StringComparison.OrdinalIgnoreCase))
                {
                    loadType = AudioClipLoadType.CompressedInMemory;
                    quality = 0.55f;
                }
                else if (path.Contains("/OGA/"))
                {
                    // Music and forest ambience: long clips compressed to Vorbis.
                    loadType = path.Contains("town_theme") ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
                    quality = 0.45f;
                }
                else if (path.Contains("/Jingles/"))
                {
                    loadType = AudioClipLoadType.DecompressOnLoad;
                    quality = 0.65f;
                }

                bool dirty = false;
                if (settings.loadType != loadType)
                {
                    settings.loadType = loadType;
                    dirty = true;
                }

                if (settings.compressionFormat != format)
                {
                    settings.compressionFormat = format;
                    dirty = true;
                }

                if (Mathf.Abs(settings.quality - quality) > 0.001f)
                {
                    settings.quality = quality;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                    changed++;
                }
            }

            AssetDatabase.SaveAssets();
            return changed;
        }

        private static bool Set(TextureImporter importer, bool needsChange, Action apply)
        {
            if (!needsChange)
            {
                return false;
            }

            apply();
            return true;
        }
    }
}
