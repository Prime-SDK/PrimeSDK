using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Editor {

    internal enum BuildAssetCategory {
        Texture,
        Audio,
        Model,
        Material,
        Shader,
        Font,
        Other
    }

    [Flags]
    internal enum OptimizerTextureExtensions {
        PNG = 1 << 0,
        JPG = 1 << 1,
        TIF = 1 << 2,
        TGA = 1 << 3,
        PSD = 1 << 4,
        EXR = 1 << 5,
        BMP = 1 << 6,
        PSB = 1 << 7,
        SpriteAtlas = 1 << 8,
        JPEG = 1 << 9,
        All = PNG | JPG | TIF | TGA | PSD | EXR | BMP | PSB | SpriteAtlas | JPEG
    }

    [Flags]
    internal enum OptimizerAudioExtensions {
        MP3 = 1 << 0,
        OGG = 1 << 1,
        WAV = 1 << 2,
        All = MP3 | OGG | WAV
    }

    [Flags]
    internal enum OptimizerTextureImporterTypes {
        Default = 1 << 0,
        NormalMap = 1 << 1,
        GUI = 1 << 2,
        Sprite = 1 << 3,
        Cursor = 1 << 4,
        Cookie = 1 << 5,
        Lightmap = 1 << 6,
        DirectionalLightmap = 1 << 7,
        Shadowmask = 1 << 8,
        SingleChannel = 1 << 9,
        All = Default | NormalMap | GUI | Sprite | Cursor | Cookie | Lightmap | DirectionalLightmap | Shadowmask | SingleChannel
    }

    [Flags]
    internal enum OptimizerPlatforms {
        Windows = 1 << 0,
        DedicatedServer = 1 << 1,
        Android = 1 << 2,
        iPhone = 1 << 3,
        WebGL = 1 << 4,
        All = Windows | DedicatedServer | Android | iPhone | WebGL
    }

    internal sealed class BuildAssetInfo {

        public string Path;
        public long SizeBytes;
        public long SourceSizeBytes;
        public string TypeName;
        public BuildAssetCategory Category;

    }

    internal sealed class BuildAssetAnalysis {

        public List<BuildAssetInfo> Assets = new();
        public long TotalSizeBytes;

        public string StatusMessage {
            get {
                return $"Assets: {Assets.Count} | Estimated target size: {BuildAssetAnalyzer.FormatBytes(TotalSizeBytes)}";
            }
        }

    }

    internal sealed class BuildAssetOptimizationCandidate {

        public BuildAssetInfo Asset;
        public bool Selected = true;
        public string Reason = string.Empty;

    }

    internal sealed class BuildAssetOptimizationPlan {

        public List<BuildAssetOptimizationCandidate> Textures = new();
        public List<BuildAssetOptimizationCandidate> Audio = new();
        public List<BuildAssetOptimizationCandidate> Models = new();
        public List<BuildAssetOptimizationCandidate> Materials = new();

        public IEnumerable<BuildAssetOptimizationCandidate> AllCandidates {
            get {
                return Textures.Concat(Audio).Concat(Models).Concat(Materials);
            }
        }

        public IEnumerable<BuildAssetOptimizationCandidate> SelectedCandidates {
            get {
                return AllCandidates.Where(candidate => candidate.Selected);
            }
        }

    }

    internal sealed class BuildAssetOptimizationProfile {

        public bool OptimizeTextures = true;
        public bool OptimizeAudio = true;
        public bool OptimizeModels = true;
        public bool OptimizeMaterials = true;

        public bool TextureGenerateMipMaps = false;
        public bool TextureOverrideGenerateMipMaps = true;
        public int TextureMaxSize = 1024;
        public bool TextureOverrideMaxSize = true;
        public TextureResizeAlgorithm TextureResizeAlgorithm = TextureResizeAlgorithm.Mitchell;
        public bool TextureOverrideResizeAlgorithm = false;
        public TextureImporterFormat TextureFormat = TextureImporterFormat.Automatic;
        public bool TextureOverrideFormat = false;
        public TextureImporterCompression TextureCompression = TextureImporterCompression.Compressed;
        public bool TextureOverrideCompression = true;
        public bool TextureUseCrunchCompression = true;
        public bool TextureOverrideCrunchCompression = true;
        public int TextureCompressionQuality = 50;
        public bool TextureOverrideCompressionQuality = true;
        public bool TextureDisablePlatformOverrides = false;
        public OptimizerPlatforms TexturePlatformsToDisable = OptimizerPlatforms.WebGL;
        public bool TextureResizeSourceFiles = false;
        public bool TextureSkipResizeIfReadWrite = true;
        public OptimizerTextureExtensions TextureExtensions = OptimizerTextureExtensions.All;
        public OptimizerTextureImporterTypes TextureImporterTypes = OptimizerTextureImporterTypes.All;
        public bool TextureExcludeFolders = true;
        public List<string> TextureExcludedFolders = new() { "WebGLTemplates" };
        public bool TextureIncludeFolders = false;
        public List<string> TextureIncludedFolders = new();

        public bool AudioForceToMono = false;
        public bool AudioOverrideForceToMono = false;
        public bool AudioLoadInBackground = true;
        public bool AudioOverrideLoadInBackground = true;
        public bool AudioAmbisonic = false;
        public bool AudioOverrideAmbisonic = false;
        public bool AudioPreloadAudioData = false;
        public bool AudioOverridePreloadAudioData = false;
        public AudioClipLoadType AudioLoadType = AudioClipLoadType.DecompressOnLoad;
        public bool AudioOverrideLoadType = true;
        public AudioCompressionFormat AudioCompressionFormat = AudioCompressionFormat.Vorbis;
        public bool AudioOverrideCompressionFormat = true;
        public AudioSampleRateSetting AudioSampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        public bool AudioOverrideSampleRate = false;
        public float AudioQuality = 0.6f;
        public bool AudioOverrideQuality = true;
        public OptimizerAudioExtensions AudioExtensions = OptimizerAudioExtensions.All;

        public ModelImporterMeshCompression ModelMeshCompression = ModelImporterMeshCompression.Medium;
        public bool ModelOverrideMeshCompression = true;
        public bool ModelDisableReadWrite = true;
        public bool ModelOptimizeMesh = true;

        public bool MaterialOverrideGPUInstancing = true;
        public bool MaterialEnableGPUInstancing = false;
        public bool MaterialChangeShaders = false;
        public string MaterialOldShader = "Standard";
        public string MaterialNewShader = "Legacy Shaders/Diffuse";

    }

    internal sealed class BuildAssetOptimizationResult {

        public int TextureCount;
        public int AudioCount;
        public int ModelCount;
        public int MaterialCount;
        public int SkippedCount;
        public int TextureAlignmentIssueCount;
        public bool Canceled;

        public string StatusMessage {
            get {
                string message = $"Optimized textures: {TextureCount}, audio: {AudioCount}, models: {ModelCount}, materials: {MaterialCount}, skipped: {SkippedCount}";
                if (TextureAlignmentIssueCount > 0) message += $", texture alignment issues: {TextureAlignmentIssueCount}";
                return Canceled ? $"Optimization stopped. {message}" : message;
            }
        }

    }

    internal static class BuildAssetAnalyzer {

        private const string WebGLPlatformName = "WebGL";
        private const int LegacyTextureMaxSizeWebGL = 2048;
        private const int LegacyTextureCompressionQuality = 75;
        private const float LegacyAudioCompressionQuality = 0.6f;

        private static readonly Dictionary<OptimizerPlatforms, string> PlatformNames = new() {
            { OptimizerPlatforms.WebGL, "WebGL" },
            { OptimizerPlatforms.Android, "Android" },
            { OptimizerPlatforms.iPhone, "iPhone" },
            { OptimizerPlatforms.Windows, "Standalone" },
            { OptimizerPlatforms.DedicatedServer, "Server" }
        };

        private const int ScanBatchSize = 64;
        private const int OptimizationBatchSize = 16;

        internal static string ReportsFolder => Path.Combine(PackageTools.ProjectPath, "Logs", "BuildReports").NormalizePath();

        public static BuildAssetAnalysis AnalyzeEnabledBuildScenes(BuildTarget? target = null, long? exportSize = null) {
            var analysis = new BuildAssetAnalysis();
            BuildTarget buildTarget = target ?? EditorUserBuildSettings.activeBuildTarget;
            PrimeEditorDialog.RunProgress("PrimeSDK Build Analysis", AnalyzeScenes(analysis, buildTarget));
            SaveReport(analysis, buildTarget, exportSize);
            return analysis;
        }

        private static IEnumerable<(string, float)> AnalyzeScenes(BuildAssetAnalysis analysis, BuildTarget target) {
            yield return ("Collecting scene dependencies…", 0f);
            string[] scenes = GetEnabledBuildScenes();
            if (scenes.Length == 0) {
                throw new InvalidOperationException("No enabled scenes in Build Settings.");
            }

            var paths = new HashSet<string>(AssetDatabase.GetDependencies(scenes, true) ?? Array.Empty<string>());
            int index = 0;
            foreach (string path in paths) {
                if (index % ScanBatchSize == 0) {
                    yield return ($"Analyzing assets ({index}/{paths.Count})…", index / (float)paths.Count);
                }
                index++;

                if (!IsProjectAssetPath(path)) continue;
                Type assetType = AssetDatabase.GetMainAssetTypeAtPath(path);
                BuildAssetCategory category = Categorize(path, assetType);
                BuildAssetInfo asset = ReadAssetInfo(path, assetType, category, target);
                analysis.Assets.Add(asset);
                analysis.TotalSizeBytes += asset.SizeBytes;
            }
            analysis.Assets.Sort((left, right) => right.SizeBytes.CompareTo(left.SizeBytes));
        }

        public static BuildAssetOptimizationPlan CreateOptimizationPlan(BuildAssetAnalysis analysis, BuildAssetOptimizationProfile profile) {
            if (analysis == null) {
                return new BuildAssetOptimizationPlan();
            }

            BuildAssetOptimizationPlan plan = new();
            foreach (BuildAssetInfo asset in analysis.Assets) {
                if (!asset.Path.StartsWith("Assets/", StringComparison.Ordinal)) {
                    continue;
                }

                BuildAssetOptimizationCandidate candidate = new() {
                    Asset = asset
                };

                switch (asset.Category) {
                    case BuildAssetCategory.Texture: {
                        if (profile.OptimizeTextures && IsTextureCandidate(asset.Path, profile, out string reason)) {
                            candidate.Reason = reason;
                            plan.Textures.Add(candidate);
                        }
                        break;
                    }
                    case BuildAssetCategory.Audio: {
                        if (profile.OptimizeAudio && IsAudioCandidate(asset.Path, profile, out string reason)) {
                            candidate.Reason = reason;
                            plan.Audio.Add(candidate);
                        }
                        break;
                    }
                    case BuildAssetCategory.Model: {
                        if (profile.OptimizeModels) {
                            candidate.Reason = "Model importer";
                            plan.Models.Add(candidate);
                        }
                        break;
                    }
                    case BuildAssetCategory.Material: {
                        if (profile.OptimizeMaterials) {
                            candidate.Reason = "Material";
                            plan.Materials.Add(candidate);
                        }
                        break;
                    }
                }
            }

            return plan;
        }

        public static BuildAssetOptimizationPlan CreateAllAssetsOptimizationPlan(BuildAssetOptimizationProfile profile, BuildTarget target) {
            var plan = new BuildAssetOptimizationPlan();
            PrimeEditorDialog.RunProgress("PrimeSDK Asset Scan", ScanProjectAssets(plan, profile, target));
            return plan;
        }

        private static IEnumerable<(string, float)> ScanProjectAssets(BuildAssetOptimizationPlan plan, BuildAssetOptimizationProfile profile, BuildTarget target) {
            yield return ("Collecting project assets…", 0f);
            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { "Assets" });
            var uniquePaths = new HashSet<string>();
            for (int index = 0; index < guids.Length; index++) {
                if (index % ScanBatchSize == 0) {
                    yield return ($"Scanning project assets ({index}/{guids.Length})…", index / (float)guids.Length);
                }

                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (!string.IsNullOrEmpty(path) && uniquePaths.Add(path)) {
                    AddAllAssetsOptimizationCandidate(plan, path, profile, target);
                }
            }
        }

        public static BuildAssetOptimizationResult OptimizeEnabledBuildSceneAssets() {
            BuildAssetOptimizationProfile profile = new() {
                TextureMaxSize = LegacyTextureMaxSizeWebGL,
                TextureCompressionQuality = LegacyTextureCompressionQuality,
                AudioForceToMono = true,
                AudioOverrideForceToMono = true,
                AudioPreloadAudioData = true,
                AudioOverridePreloadAudioData = true,
                AudioLoadType = AudioClipLoadType.CompressedInMemory,
                AudioQuality = LegacyAudioCompressionQuality,
                ModelDisableReadWrite = true,
                ModelOptimizeMesh = true,
                OptimizeMaterials = false
            };
            BuildAssetAnalysis analysis = AnalyzeEnabledBuildScenes();
            BuildAssetOptimizationPlan plan = CreateOptimizationPlan(analysis, profile);
            return ApplyOptimization(plan, profile);
        }

        public static BuildAssetOptimizationResult ApplyOptimization(BuildAssetOptimizationPlan plan, BuildAssetOptimizationProfile profile, BuildAssetCategory? category = null, BuildTarget? target = null) {
            var result = new BuildAssetOptimizationResult();
            List<BuildAssetOptimizationCandidate> candidates = plan.SelectedCandidates
                .Where(candidate => !category.HasValue || candidate.Asset.Category == category.Value).ToList();
            if (candidates.Count == 0) return result;

            BuildTarget buildTarget = target ?? EditorUserBuildSettings.activeBuildTarget;
            try {
                PrimeEditorDialog.RunProgress("PrimeSDK Asset Optimization", OptimizeAssets(candidates, profile, buildTarget, result));
            }
            catch (OperationCanceledException) {
                result.Canceled = true;
            }
            return result;
        }

        private static IEnumerable<(string, float)> OptimizeAssets(List<BuildAssetOptimizationCandidate> candidates,
            BuildAssetOptimizationProfile profile, BuildTarget target, BuildAssetOptimizationResult result) {
            try {
                for (int start = 0; start < candidates.Count; start += OptimizationBatchSize) {
                    yield return ($"Applying asset settings ({start}/{candidates.Count})…", 0.9f * start / candidates.Count);
                    int end = Math.Min(start + OptimizationBatchSize, candidates.Count);
                    AssetDatabase.StartAssetEditing();
                    try {
                        for (int index = start; index < end; index++) {
                            OptimizeCandidate(candidates[index].Asset, profile, target, result);
                        }
                    }
                    finally {
                        AssetDatabase.StopAssetEditing();
                    }
                }
            }
            finally {
                AssetDatabase.Refresh();
            }

            if (!profile.TextureResizeSourceFiles) yield break;
            for (int index = 0; index < candidates.Count; index++) {
                if (index % ScanBatchSize == 0) {
                    yield return ($"Verifying imported texture dimensions ({index}/{candidates.Count})…", 0.9f + 0.1f * index / candidates.Count);
                }
                BuildAssetInfo asset = candidates[index].Asset;
                if (asset.Category == BuildAssetCategory.Texture && !VerifyTextureAlignment(asset.Path, profile, target)) {
                    result.TextureAlignmentIssueCount++;
                }
            }
        }

        private static void OptimizeCandidate(BuildAssetInfo asset, BuildAssetOptimizationProfile profile, BuildTarget target, BuildAssetOptimizationResult result) {
            bool changed = asset.Category switch {
                BuildAssetCategory.Texture => OptimizeTexture(asset.Path, profile, target),
                BuildAssetCategory.Audio => OptimizeAudio(asset.Path, profile),
                BuildAssetCategory.Model => OptimizeModel(asset.Path, profile),
                BuildAssetCategory.Material => OptimizeMaterial(asset.Path, profile),
                _ => false
            };
            if (!changed) {
                result.SkippedCount++;
                return;
            }

            switch (asset.Category) {
                case BuildAssetCategory.Texture: result.TextureCount++; break;
                case BuildAssetCategory.Audio: result.AudioCount++; break;
                case BuildAssetCategory.Model: result.ModelCount++; break;
                case BuildAssetCategory.Material: result.MaterialCount++; break;
            }
        }

        private static void AddAllAssetsOptimizationCandidate(BuildAssetOptimizationPlan plan, string path, BuildAssetOptimizationProfile profile, BuildTarget target) {
            if (path.StartsWith("Assets/", StringComparison.Ordinal) == false) {
                return;
            }

            Type assetType = AssetDatabase.GetMainAssetTypeAtPath(path);
            BuildAssetCategory category = Categorize(path, assetType);
            string reason;

            switch (category) {
                case BuildAssetCategory.Texture:
                    if (!profile.OptimizeTextures || !IsTextureCandidate(path, profile, out reason)) {
                        return;
                    }
                    plan.Textures.Add(CreateOptimizationCandidate(path, assetType, category, reason, target));
                    break;
                case BuildAssetCategory.Audio:
                    if (!profile.OptimizeAudio || !IsAudioCandidate(path, profile, out reason)) {
                        return;
                    }
                    plan.Audio.Add(CreateOptimizationCandidate(path, assetType, category, reason, target));
                    break;
                case BuildAssetCategory.Model:
                    if (!profile.OptimizeModels || AssetImporter.GetAtPath(path) is not ModelImporter) {
                        return;
                    }
                    plan.Models.Add(CreateOptimizationCandidate(path, assetType, category, "Model importer", target));
                    break;
                case BuildAssetCategory.Material:
                    if (profile.OptimizeMaterials && path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) {
                        plan.Materials.Add(CreateOptimizationCandidate(path, assetType, category, "Material", target));
                    }
                    break;
            }
        }

        private static BuildAssetOptimizationCandidate CreateOptimizationCandidate(string path, Type assetType, BuildAssetCategory category, string reason, BuildTarget target) {
            return new BuildAssetOptimizationCandidate {
                Asset = ReadAssetInfo(path, assetType, category, target),
                Reason = reason
            };
        }

        private static BuildAssetInfo ReadAssetInfo(string path, Type assetType, BuildAssetCategory category, BuildTarget target) {
            long sourceSizeBytes = GetFileSizeForAssetPath(path);
            return new BuildAssetInfo {
                Path = path,
                SizeBytes = EstimateBuildSizeForAssetPath(path, category, sourceSizeBytes, target),
                SourceSizeBytes = sourceSizeBytes,
                TypeName = assetType != null ? assetType.Name : "Unknown",
                Category = category
            };
        }

        public static string FormatBytes(long bytes) {
            string[] units = { "B", "KB", "MB", "GB" };
            double value = bytes;
            int unitIndex = 0;
            while (value >= 1024 && unitIndex < units.Length - 1) {
                value /= 1024;
                unitIndex++;
            }
            return $"{value:0.##} {units[unitIndex]}";
        }

        public static long GetCandidatesSize(IEnumerable<BuildAssetOptimizationCandidate> candidates) {
            return candidates?.Sum(candidate => candidate.Asset.SizeBytes) ?? 0;
        }

        private static bool OptimizeTexture(string path, BuildAssetOptimizationProfile profile, BuildTarget target) {
            bool changed = false;

            if (Path.GetExtension(path).Equals(".spriteatlasv2", StringComparison.OrdinalIgnoreCase)) {
                changed |= OptimizeSpriteAtlas(path, profile);
                return changed;
            }

            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) {
                return false;
            }

            if (profile.TextureOverrideGenerateMipMaps && importer.mipmapEnabled != profile.TextureGenerateMipMaps) {
                importer.mipmapEnabled = profile.TextureGenerateMipMaps;
                changed = true;
            }
            if (profile.TextureOverrideMaxSize && importer.maxTextureSize != profile.TextureMaxSize) {
                importer.maxTextureSize = profile.TextureMaxSize;
                changed = true;
            }
            if (profile.TextureOverrideCompression && importer.textureCompression != profile.TextureCompression) {
                importer.textureCompression = profile.TextureCompression;
                changed = true;
            }
            if (profile.TextureOverrideCrunchCompression && !(profile.TextureSkipResizeIfReadWrite && importer.isReadable) && importer.crunchedCompression != profile.TextureUseCrunchCompression) {
                importer.crunchedCompression = profile.TextureUseCrunchCompression;
                changed = true;
            }
            if (profile.TextureOverrideCompressionQuality && importer.compressionQuality != profile.TextureCompressionQuality) {
                importer.compressionQuality = profile.TextureCompressionQuality;
                changed = true;
            }

            TextureImporterPlatformSettings defaultSettings = importer.GetDefaultPlatformTextureSettings();
            if (profile.TextureOverrideResizeAlgorithm && defaultSettings.resizeAlgorithm != profile.TextureResizeAlgorithm) {
                defaultSettings.resizeAlgorithm = profile.TextureResizeAlgorithm;
                importer.SetPlatformTextureSettings(defaultSettings);
                changed = true;
            }
            if (profile.TextureOverrideFormat && defaultSettings.format != profile.TextureFormat) {
                defaultSettings.format = profile.TextureFormat;
                importer.SetPlatformTextureSettings(defaultSettings);
                changed = true;
            }

            if (profile.TextureDisablePlatformOverrides) {
                changed |= DisableTexturePlatformOverrides(importer, profile.TexturePlatformsToDisable);
            }

            if (profile.TextureResizeSourceFiles) {
                changed |= ResizeSourceTextureIfNeeded(path, importer, profile, target);
            }

            if (changed) {
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }
            return changed;
        }

        private static bool OptimizeSpriteAtlas(string path, BuildAssetOptimizationProfile profile) {
            if (AssetImporter.GetAtPath(path) is not SpriteAtlasImporter importer) {
                return false;
            }

            bool changed = false;
            TextureImporterPlatformSettings platformSettings = importer.GetPlatformSettings("DefaultTexturePlatform");
            SpriteAtlasTextureSettings textureSettings = importer.textureSettings;

            if (profile.TextureOverrideGenerateMipMaps && textureSettings.generateMipMaps != profile.TextureGenerateMipMaps) {
                textureSettings.generateMipMaps = profile.TextureGenerateMipMaps;
                changed = true;
            }
            if (profile.TextureOverrideMaxSize && platformSettings.maxTextureSize != profile.TextureMaxSize) {
                platformSettings.maxTextureSize = profile.TextureMaxSize;
                changed = true;
            }
            if (profile.TextureOverrideCompression && platformSettings.textureCompression != profile.TextureCompression) {
                platformSettings.textureCompression = profile.TextureCompression;
                changed = true;
            }
            if (profile.TextureOverrideCrunchCompression && !(profile.TextureSkipResizeIfReadWrite && textureSettings.readable) && platformSettings.crunchedCompression != profile.TextureUseCrunchCompression) {
                platformSettings.crunchedCompression = profile.TextureUseCrunchCompression;
                changed = true;
            }
            if (profile.TextureOverrideCompressionQuality && platformSettings.compressionQuality != profile.TextureCompressionQuality) {
                platformSettings.compressionQuality = profile.TextureCompressionQuality;
                changed = true;
            }
            if (profile.TextureOverrideResizeAlgorithm && platformSettings.resizeAlgorithm != profile.TextureResizeAlgorithm) {
                platformSettings.resizeAlgorithm = profile.TextureResizeAlgorithm;
                changed = true;
            }
            if (profile.TextureOverrideFormat && platformSettings.format != profile.TextureFormat) {
                platformSettings.format = profile.TextureFormat;
                changed = true;
            }
            if (profile.TextureDisablePlatformOverrides) {
                changed |= DisableTexturePlatformOverrides(importer, profile.TexturePlatformsToDisable);
            }

            if (changed) {
                importer.textureSettings = textureSettings;
                importer.SetPlatformSettings(platformSettings);
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }
            return changed;
        }

        private static bool OptimizeAudio(string path, BuildAssetOptimizationProfile profile) {
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer) {
                return false;
            }

            bool changed = false;
            if (profile.AudioOverrideForceToMono && importer.forceToMono != profile.AudioForceToMono) {
                importer.forceToMono = profile.AudioForceToMono;
                changed = true;
            }
            if (profile.AudioOverrideAmbisonic && importer.ambisonic != profile.AudioAmbisonic) {
                importer.ambisonic = profile.AudioAmbisonic;
                changed = true;
            }
            if (profile.AudioOverrideLoadInBackground && importer.loadInBackground != profile.AudioLoadInBackground) {
                importer.loadInBackground = profile.AudioLoadInBackground;
                changed = true;
            }

            AudioImporterSampleSettings defaultSettings = importer.defaultSampleSettings;
            changed |= ApplyAudioSampleSettings(ref defaultSettings, profile);
            importer.defaultSampleSettings = defaultSettings;

            if (changed) {
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }
            return changed;
        }

        private static bool ApplyAudioSampleSettings(ref AudioImporterSampleSettings settings, BuildAssetOptimizationProfile profile) {
            bool changed = false;
            if (profile.AudioOverrideLoadType && settings.loadType != profile.AudioLoadType) {
                settings.loadType = profile.AudioLoadType;
                changed = true;
            }
            if (profile.AudioOverridePreloadAudioData && settings.preloadAudioData != profile.AudioPreloadAudioData) {
                settings.preloadAudioData = profile.AudioPreloadAudioData;
                changed = true;
            }
            if (profile.AudioOverrideCompressionFormat && settings.compressionFormat != profile.AudioCompressionFormat) {
                settings.compressionFormat = profile.AudioCompressionFormat;
                changed = true;
            }
            if (profile.AudioOverrideQuality && Math.Abs(settings.quality - profile.AudioQuality) > 0.001f) {
                settings.quality = profile.AudioQuality;
                changed = true;
            }
            if (profile.AudioOverrideSampleRate && settings.sampleRateSetting != profile.AudioSampleRateSetting) {
                settings.sampleRateSetting = profile.AudioSampleRateSetting;
                changed = true;
            }
            return changed;
        }

        private static bool OptimizeModel(string path, BuildAssetOptimizationProfile profile) {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) {
                return false;
            }

            bool changed = false;
            if (profile.ModelOverrideMeshCompression && importer.meshCompression != profile.ModelMeshCompression) {
                importer.meshCompression = profile.ModelMeshCompression;
                changed = true;
            }
            if (profile.ModelDisableReadWrite && importer.isReadable) {
                importer.isReadable = false;
                changed = true;
            }
            if (profile.ModelOptimizeMesh) {
                changed |= SetImporterProperty(importer, "optimizeMesh", true);
                changed |= SetImporterProperty(importer, "optimizeMeshPolygons", true);
                changed |= SetImporterProperty(importer, "optimizeMeshVertices", true);
            }

            if (changed) {
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }
            return changed;
        }

        private static bool OptimizeMaterial(string path, BuildAssetOptimizationProfile profile) {
            if (AssetDatabase.LoadMainAssetAtPath(path) is not Material material) {
                return false;
            }

            bool changed = false;
            if (profile.MaterialOverrideGPUInstancing && material.enableInstancing != profile.MaterialEnableGPUInstancing) {
                material.enableInstancing = profile.MaterialEnableGPUInstancing;
                changed = true;
            }
            if (profile.MaterialChangeShaders && material.shader != null && material.shader.name == profile.MaterialOldShader) {
                Shader shader = Shader.Find(profile.MaterialNewShader);
                if (shader == null) {
                    Logger.CreateError(nameof(BuildAssetAnalyzer), "Shader not found", profile.MaterialNewShader);
                }
                else {
                    material.shader = shader;
                    changed = true;
                }
            }

            if (changed) {
                EditorUtility.SetDirty(material);
                AssetDatabase.ImportAsset(path);
            }
            return changed;
        }

        private static bool IsTextureCandidate(string path, BuildAssetOptimizationProfile profile, out string reason) {
            reason = string.Empty;
            string normalizedPath = path.Replace('\\', '/');
            string extension = Path.GetExtension(normalizedPath).ToLowerInvariant();
            if (!profile.TextureExtensions.HasFlag(ConvertTextureExtension(extension))) {
                return false;
            }

            if (profile.TextureExcludeFolders && profile.TextureExcludedFolders.Any(folder => IsInFolder(normalizedPath, folder))) {
                return false;
            }
            if (profile.TextureIncludeFolders && !profile.TextureIncludedFolders.Any(folder => IsInFolder(normalizedPath, folder))) {
                return false;
            }

            if (extension == ".spriteatlasv2") {
                reason = "Sprite atlas";
                return true;
            }

            if (AssetImporter.GetAtPath(path) is TextureImporter importer && !profile.TextureImporterTypes.HasFlag(ConvertImporterType(importer.textureType))) {
                return false;
            }

            reason = "Texture importer";
            return true;
        }

        private static bool IsAudioCandidate(string path, BuildAssetOptimizationProfile profile, out string reason) {
            reason = string.Empty;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (!profile.AudioExtensions.HasFlag(ConvertAudioExtension(extension))) {
                return false;
            }
            reason = "Audio importer";
            return true;
        }

        private static bool IsInFolder(string assetPath, string folder) {
            if (string.IsNullOrWhiteSpace(folder)) {
                return false;
            }
            string normalizedFolder = folder.Replace('\\', '/').Trim('/');
            if (!normalizedFolder.StartsWith("Assets/", StringComparison.Ordinal)) {
                normalizedFolder = $"Assets/{normalizedFolder}";
            }
            return assetPath.StartsWith(normalizedFolder + "/", StringComparison.OrdinalIgnoreCase);
        }

        private static OptimizerTextureExtensions ConvertTextureExtension(string extension) {
            return extension switch {
                ".png" => OptimizerTextureExtensions.PNG,
                ".jpg" => OptimizerTextureExtensions.JPG,
                ".jpeg" => OptimizerTextureExtensions.JPEG,
                ".tif" => OptimizerTextureExtensions.TIF,
                ".tiff" => OptimizerTextureExtensions.TIF,
                ".tga" => OptimizerTextureExtensions.TGA,
                ".psd" => OptimizerTextureExtensions.PSD,
                ".psb" => OptimizerTextureExtensions.PSB,
                ".exr" => OptimizerTextureExtensions.EXR,
                ".bmp" => OptimizerTextureExtensions.BMP,
                ".spriteatlasv2" => OptimizerTextureExtensions.SpriteAtlas,
                _ => 0
            };
        }

        private static OptimizerAudioExtensions ConvertAudioExtension(string extension) {
            return extension switch {
                ".mp3" => OptimizerAudioExtensions.MP3,
                ".ogg" => OptimizerAudioExtensions.OGG,
                ".wav" => OptimizerAudioExtensions.WAV,
                _ => 0
            };
        }

        private static OptimizerTextureImporterTypes ConvertImporterType(TextureImporterType type) {
            return type switch {
                TextureImporterType.Default => OptimizerTextureImporterTypes.Default,
                TextureImporterType.Cookie => OptimizerTextureImporterTypes.Cookie,
                TextureImporterType.Cursor => OptimizerTextureImporterTypes.Cursor,
                TextureImporterType.DirectionalLightmap => OptimizerTextureImporterTypes.DirectionalLightmap,
                TextureImporterType.GUI => OptimizerTextureImporterTypes.GUI,
                TextureImporterType.Lightmap => OptimizerTextureImporterTypes.Lightmap,
                TextureImporterType.NormalMap => OptimizerTextureImporterTypes.NormalMap,
                TextureImporterType.Shadowmask => OptimizerTextureImporterTypes.Shadowmask,
                TextureImporterType.SingleChannel => OptimizerTextureImporterTypes.SingleChannel,
                TextureImporterType.Sprite => OptimizerTextureImporterTypes.Sprite,
                _ => OptimizerTextureImporterTypes.Default
            };
        }

        private static bool DisableTexturePlatformOverrides(TextureImporter importer, OptimizerPlatforms platforms) {
            bool changed = false;
            foreach (KeyValuePair<OptimizerPlatforms, string> platform in PlatformNames) {
                if (!platforms.HasFlag(platform.Key)) {
                    continue;
                }

                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform.Value);
                if (settings.overridden) {
                    settings.overridden = false;
                    importer.SetPlatformTextureSettings(settings);
                    changed = true;
                }
            }
            return changed;
        }

        private static bool DisableTexturePlatformOverrides(SpriteAtlasImporter importer, OptimizerPlatforms platforms) {
            bool changed = false;
            foreach (KeyValuePair<OptimizerPlatforms, string> platform in PlatformNames) {
                if (!platforms.HasFlag(platform.Key)) {
                    continue;
                }

                TextureImporterPlatformSettings settings = importer.GetPlatformSettings(platform.Value);
                if (settings.overridden) {
                    settings.overridden = false;
                    importer.SetPlatformSettings(settings);
                    changed = true;
                }
            }
            return changed;
        }

        private static bool ResizeSourceTextureIfNeeded(string path, TextureImporter importer, BuildAssetOptimizationProfile profile, BuildTarget target) {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not ".png" and not ".jpg" and not ".jpeg") return false;
            if (profile.TextureSkipResizeIfReadWrite && importer.isReadable) return false;

            Texture2D source = null;
            Texture2D resized = null;
            try {
                source = LoadTexture(path);
                if (source == null) {
                    Logger.CreateWarning(nameof(BuildAssetAnalyzer), "Cannot decode source texture", path);
                    return false;
                }

                string platformName = GetTexturePlatformName(target);
                var platform = importer.GetPlatformTextureSettings(platformName);
                int maxSize = platform.overridden ? platform.maxTextureSize : importer.maxTextureSize;
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Multiple &&
                    Math.Max(source.width, source.height) > maxSize) {
                    Logger.CreateWarning(nameof(BuildAssetAnalyzer), "Keeping source scale to preserve sprite sheet rectangles", path);
                    maxSize = Math.Max(source.width, source.height) + 3;
                }

                CalculateAlignedTextureSize(source.width, source.height, maxSize, out int contentWidth, out int contentHeight, out int width, out int height);
                bool changed = importer.npotScale != TextureImporterNPOTScale.None;
                if (width == source.width && height == source.height && contentWidth == source.width && contentHeight == source.height) {
                    if (changed) importer.npotScale = TextureImporterNPOTScale.None;
                    return changed;
                }

                if (contentWidth != source.width || contentHeight != source.height) {
                    resized = new Texture2D(contentWidth, contentHeight, TextureFormat.RGBA32, false);
                    RenderTexture buffer = RenderTexture.GetTemporary(contentWidth, contentHeight);
                    RenderTexture previous = RenderTexture.active;
                    try {
                        Graphics.Blit(source, buffer);
                        RenderTexture.active = buffer;
                        resized.ReadPixels(new Rect(0, 0, contentWidth, contentHeight), 0, 0);
                        resized.Apply();
                    }
                    finally {
                        RenderTexture.active = previous;
                        RenderTexture.ReleaseTemporary(buffer);
                    }
                }

                bool png = extension == ".png";
                byte[] bytes = EncodeAlignedTexture(resized != null ? resized : source, width, height, png, profile.TextureCompressionQuality);
                if (bytes == null || bytes.Length == 0) throw new IOException("Unable to encode " + path);
                File.WriteAllBytes(path, bytes);
                importer.npotScale = TextureImporterNPOTScale.None;
                return true;
            }
            catch (Exception exception) {
                Logger.CreateWarning(nameof(BuildAssetAnalyzer), "Cannot resize source texture", path, exception.Message);
                return false;
            }
            finally {
                if (resized != null) UnityEngine.Object.DestroyImmediate(resized);
                if (source != null) UnityEngine.Object.DestroyImmediate(source);
            }
        }

        private static bool VerifyTextureAlignment(string path, BuildAssetOptimizationProfile profile, BuildTarget target) {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not ".png" and not ".jpg" and not ".jpeg") return true;
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return false;
            if (profile.TextureSkipResizeIfReadWrite && importer.isReadable) return true;

            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (!HasAlignedDimensions(width, height)) {
                Logger.CreateWarning(nameof(BuildAssetAnalyzer), "Source texture dimensions must be multiples of four", path, $"{width} × {height}");
                return false;
            }

            if (target != EditorUserBuildSettings.activeBuildTarget) return true;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null && HasAlignedDimensions(texture.width, texture.height)) return true;
            Logger.CreateWarning(nameof(BuildAssetAnalyzer), "Imported texture dimensions do not support DXT blocks", path,
                texture == null ? "Texture unavailable" : $"{texture.width} × {texture.height}");
            return false;
        }

        private static bool HasAlignedDimensions(int width, int height) => width > 0 && height > 0 && width % 4 == 0 && height % 4 == 0;

        internal static void CalculateAlignedTextureSize(int width, int height, int maxSize,
            out int contentWidth, out int contentHeight, out int alignedWidth, out int alignedHeight) {
            int alignedLimit = Mathf.Max(4, maxSize - maxSize % 4);
            float scale = Mathf.Min(1f, alignedLimit / (float)Mathf.Max(width, height));
            contentWidth = Mathf.Clamp(Mathf.RoundToInt(width * scale), 1, alignedLimit);
            contentHeight = Mathf.Clamp(Mathf.RoundToInt(height * scale), 1, alignedLimit);
            alignedWidth = (contentWidth + 3) & ~3;
            alignedHeight = (contentHeight + 3) & ~3;
        }

        private static byte[] EncodeAlignedTexture(Texture2D content, int width, int height, bool png, int quality) {
            int contentWidth = content.width;
            int contentHeight = content.height;
            if (width == contentWidth && height == contentHeight)
                return png ? content.EncodeToPNG() : content.EncodeToJPG(quality);

            Color32[] pixels = content.GetPixels32();
            Color32[] padded = new Color32[width * height];
            for (int y = 0; y < (png ? contentHeight : height); y++) {
                int sourceRow = Mathf.Min(y, contentHeight - 1) * contentWidth;
                int destinationRow = y * width;
                Array.Copy(pixels, sourceRow, padded, destinationRow, contentWidth);
                if (!png) {
                    Color32 edge = pixels[sourceRow + contentWidth - 1];
                    for (int x = contentWidth; x < width; x++) padded[destinationRow + x] = edge;
                }
            }

            Texture2D result = new(width, height, TextureFormat.RGBA32, false);
            try {
                result.SetPixels32(padded);
                result.Apply();
                return png ? result.EncodeToPNG() : result.EncodeToJPG(quality);
            }
            finally {
                UnityEngine.Object.DestroyImmediate(result);
            }
        }

        private static Texture2D LoadTexture(string path) {
            if (!File.Exists(path)) return null;
            byte[] fileData = File.ReadAllBytes(path);
            Texture2D texture = new(2, 2, TextureFormat.RGBA32, false);
            if (texture.LoadImage(fileData)) return texture;
            UnityEngine.Object.DestroyImmediate(texture);
            return null;
        }

        private static bool SetImporterProperty<T>(AssetImporter importer, string propertyName, T value) {
            PropertyInfo propertyInfo = importer.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (propertyInfo == null || propertyInfo.CanWrite == false || propertyInfo.PropertyType != typeof(T)) {
                return false;
            }

            object currentValue = propertyInfo.GetValue(importer);
            if (Equals(currentValue, value)) {
                return false;
            }

            propertyInfo.SetValue(importer, value);
            return true;
        }

        private static BuildAssetCategory Categorize(string path, Type assetType) {
            if (assetType == typeof(Texture2D) || assetType == typeof(Sprite) || Path.GetExtension(path).Equals(".spriteatlasv2", StringComparison.OrdinalIgnoreCase)) {
                return BuildAssetCategory.Texture;
            }
            if (assetType == typeof(AudioClip)) {
                return BuildAssetCategory.Audio;
            }
            if (assetType == typeof(Material)) {
                return BuildAssetCategory.Material;
            }
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is ".fbx" or ".obj" or ".dae" or ".blend") {
                return BuildAssetCategory.Model;
            }
            if (assetType != null && (assetType.Name == "Shader" || assetType.Name == "ComputeShader")) {
                return BuildAssetCategory.Shader;
            }
            if (extension is ".shader" or ".cginc" or ".hlsl" or ".compute") {
                return BuildAssetCategory.Shader;
            }
            if (assetType != null && (assetType.Name == "Font" || assetType.Name == "TMP_FontAsset" || assetType.Name == "FontAsset")) {
                return BuildAssetCategory.Font;
            }
            if (extension is ".ttf" or ".otf" or ".fnt" or ".fontsettings") {
                return BuildAssetCategory.Font;
            }
            return BuildAssetCategory.Other;
        }

        private static bool IsProjectAssetPath(string path) {
            return string.IsNullOrEmpty(path) == false
                && (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal));
        }

        private static long GetFileSizeForAssetPath(string path) {
            string fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath)) {
                return new FileInfo(fullPath).Length;
            }
            return 0;
        }

        private static string[] GetEnabledBuildScenes() {
            return EditorBuildSettings.scenes
                .Where(scene => scene.enabled && string.IsNullOrEmpty(scene.path) == false)
                .Select(scene => scene.path)
                .ToArray();
        }

        private static void SaveReport(BuildAssetAnalysis analysis, BuildTarget? target, long? exportSize) {
            try {
                string reportsFolder = ReportsFolder;
                Directory.CreateDirectory(reportsFolder);
                string reportPath = Path.Combine(reportsFolder, $"PrimeSDK_BuildAnalysis_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fffffff}.txt").NormalizePath();
                StringBuilder builder = new();
                builder.AppendLine("PrimeSDK Build Analysis");
                builder.AppendLine(analysis.StatusMessage);
                builder.AppendLine($"Target: {target ?? EditorUserBuildSettings.activeBuildTarget}");
                if (exportSize.HasValue) {
                    builder.AppendLine($"Build export size: {FormatBytes(exportSize.Value)} ({exportSize.Value} bytes)");
                }
                builder.AppendLine();
                foreach (BuildAssetInfo asset in analysis.Assets.Take(200)) {
                    builder.AppendLine($"{FormatBytes(asset.SizeBytes),10} estimated | {FormatBytes(asset.SourceSizeBytes),10} source | {asset.Category,-8} | {asset.Path}");
                }
                File.WriteAllText(reportPath, builder.ToString());
            }
            catch (Exception exception) {
                Logger.CreateWarning(nameof(BuildAssetAnalyzer), "Failed to save build analysis report", exception.Message);
            }
        }

        private static long EstimateBuildSizeForAssetPath(string path, BuildAssetCategory category, long sourceSizeBytes, BuildTarget target) {
            try {
                return category switch {
                    BuildAssetCategory.Texture => EstimateTextureBuildSize(path, sourceSizeBytes, target),
                    BuildAssetCategory.Audio => EstimateAudioBuildSize(path, sourceSizeBytes),
                    BuildAssetCategory.Model => EstimateModelBuildSize(path, sourceSizeBytes),
                    BuildAssetCategory.Material => Math.Max(512, sourceSizeBytes),
                    BuildAssetCategory.Shader => Math.Max(1024, sourceSizeBytes),
                    BuildAssetCategory.Font => Math.Max(1024, sourceSizeBytes),
                    _ => sourceSizeBytes
                };
            }
            catch (Exception exception) {
                Logger.CreateWarning(nameof(BuildAssetAnalyzer), "Failed to estimate build size", path, exception.Message);
                return sourceSizeBytes;
            }
        }

        private static long EstimateTextureBuildSize(string path, long sourceSizeBytes, BuildTarget target) {
            if (Path.GetExtension(path).Equals(".spriteatlasv2", StringComparison.OrdinalIgnoreCase)) {
                return sourceSizeBytes;
            }

            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) {
                return sourceSizeBytes;
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) {
                return sourceSizeBytes;
            }

            TextureImporterPlatformSettings settings = GetEffectiveTexturePlatformSettings(importer, target);
            int maxSize = settings.maxTextureSize > 0 ? settings.maxTextureSize : importer.maxTextureSize;
            int width = texture.width;
            int height = texture.height;
            if (maxSize > 0 && (width > maxSize || height > maxSize)) {
                float scale = width >= height ? maxSize / (float)width : maxSize / (float)height;
                width = Mathf.Max(4, Mathf.RoundToInt(width * scale));
                height = Mathf.Max(4, Mathf.RoundToInt(height * scale));
            }

            TextureImporterFormat format = settings.format;
            float bitsPerPixel = GetEstimatedTextureBitsPerPixel(format, importer.textureCompression);
            long estimated = Mathf.CeilToInt(width * height * bitsPerPixel / 8.0f);
            if (importer.mipmapEnabled) {
                estimated = Mathf.CeilToInt(estimated * 1.33f);
            }
            return Math.Max(512, estimated);
        }

        private static TextureImporterPlatformSettings GetEffectiveTexturePlatformSettings(TextureImporter importer, BuildTarget target) {
            string platformName = GetTexturePlatformName(target);
            TextureImporterPlatformSettings platformSettings = importer.GetPlatformTextureSettings(platformName);
            if (platformSettings.overridden) {
                return platformSettings;
            }
            return importer.GetDefaultPlatformTextureSettings();
        }

        private static string GetTexturePlatformName(BuildTarget target) {
            return target switch {
                BuildTarget.WebGL => "WebGL",
                BuildTarget.Android => "Android",
                BuildTarget.iOS => "iPhone",
                BuildTarget.StandaloneWindows or BuildTarget.StandaloneWindows64 or BuildTarget.StandaloneOSX or BuildTarget.StandaloneLinux64 => "Standalone",
                _ => "DefaultTexturePlatform"
            };
        }

        private static float GetEstimatedTextureBitsPerPixel(TextureImporterFormat format, TextureImporterCompression compression) {
            return format.ToString() switch {
                "RGBA32" => 32,
                "ARGB32" => 32,
                "BGRA32" => 32,
                "RGB24" => 24,
                "Alpha8" => 8,
                "R8" => 8,
                "R16" => 16,
                "RG16" => 16,
                "RG32" => 32,
                "RGBA64" => 64,
                "DXT1" => 4,
                "DXT5" => 8,
                "BC4" => 4,
                "BC5" => 8,
                "BC6H" => 8,
                "BC7" => 8,
                "ETC_RGB4" => 4,
                "ETC2_RGB4" => 4,
                "ETC2_RGBA8" => 8,
                "ETC2_RGBA1" => 4,
                "PVRTC_RGB2" => 2,
                "PVRTC_RGBA2" => 2,
                "PVRTC_RGB4" => 4,
                "PVRTC_RGBA4" => 4,
                "ASTC_4x4" => 8,
                "ASTC_5x5" => 5.12f,
                "ASTC_6x6" => 3.56f,
                "ASTC_8x8" => 2,
                "ASTC_10x10" => 1.28f,
                "ASTC_12x12" => 0.89f,
                "Automatic" => compression == TextureImporterCompression.Uncompressed ? 32 : 8,
                "AutomaticCompressed" => compression == TextureImporterCompression.Uncompressed ? 32 : 8,
                _ => compression == TextureImporterCompression.Uncompressed ? 32 : 8
            };
        }

        private static long EstimateAudioBuildSize(string path, long sourceSizeBytes) {
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer) {
                return sourceSizeBytes;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            double ratio = settings.compressionFormat switch {
                AudioCompressionFormat.PCM => 1.0,
                AudioCompressionFormat.ADPCM => 0.28,
                AudioCompressionFormat.Vorbis => Math.Max(0.08, settings.quality),
                AudioCompressionFormat.MP3 => Math.Max(0.08, settings.quality),
                _ => 0.6
            };
            if (settings.loadType == AudioClipLoadType.DecompressOnLoad && settings.compressionFormat != AudioCompressionFormat.PCM) {
                ratio = Math.Max(ratio, 0.75);
            }
            if (importer.forceToMono) {
                ratio *= 0.55;
            }
            return Math.Max(1024, (long)(sourceSizeBytes * ratio));
        }

        private static long EstimateModelBuildSize(string path, long sourceSizeBytes) {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) {
                return sourceSizeBytes;
            }

            double ratio = importer.meshCompression switch {
                ModelImporterMeshCompression.Off => 1.0,
                ModelImporterMeshCompression.Low => 0.85,
                ModelImporterMeshCompression.Medium => 0.7,
                ModelImporterMeshCompression.High => 0.55,
                _ => 1.0
            };
            if (!importer.isReadable) {
                ratio *= 0.85;
            }
            return Math.Max(1024, (long)(sourceSizeBytes * ratio));
        }

    }

}
