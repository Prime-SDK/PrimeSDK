using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Editor {

    internal sealed class BuildOptimizerView : VisualElement {

        private enum OptimizerStep {
            Overview,
            Textures,
            Audio,
            Models,
            Materials,
            Apply
        }

        private const string CurrentBuildsFolderPathKey = "CurrentBuildsFolderPath";
        private const string CurrentBuildFileNameKey = "CurrentBuildFileName";
        private const string CurrentBuildExportFormatKey = "CurrentBuildExportFormat";
        private const int TopAssetCount = 12;

        private readonly BuildAssetOptimizationProfile profile = new();
        private readonly Dictionary<OptimizerStep, Button> stepButtons = new();

        private Label statusLabel;
        private VisualElement summaryCards;
        private VisualElement categoryContainer;
        private VisualElement topAssetsContainer;
        private VisualElement wizardContainer;
        private Label wizardStatusLabel;

        private BuildAssetAnalysis currentAnalysis;
        private bool allProjectAssets;
        private BuildAssetOptimizationPlan currentPlan = new();
        private long lastBuildSizeBytes;
        private OptimizerStep currentStep = OptimizerStep.Overview;

        public BuildOptimizerView() {
            style.flexGrow = 1;
            BuildLayout();
            RebuildPlan();
            RenderEmptyState();
            RenderWizard();
        }

        private void BuildLayout() {
            VisualTreeReference.LoadVisualTree("PrimeBuildOptimizer").CloneTree(this);
            this.Q<Button>("BuildAndAnalyze").clicked += BuildAndAnalyze;
            this.Q<Button>("AnalyzeOnly").clicked += AnalyzeOnly;
            this.Q<Button>("OpenReports").clicked += OpenReportsFolder;
            statusLabel = this.Q<Label>("Status");
            summaryCards = this.Q("SummaryCards");
            categoryContainer = this.Q("Categories");
            topAssetsContainer = this.Q("TopAssets");
            wizardStatusLabel = this.Q<Label>("WizardStatus");
            wizardContainer = this.Q("WizardBody");
            this.Q<Button>("Back").clicked += () => SetStep(GetPreviousStep());
            this.Q<Button>("Next").clicked += () => SetStep(GetNextStep());
            var scope = this.Q<DropdownField>("AssetScope");
            scope.choices = new List<string> { "Build Scene Dependencies", "All Project Assets" };
            scope.index = 0;
            scope.RegisterValueChangedCallback(_ => {
                bool previousScope = allProjectAssets;
                allProjectAssets = scope.index == 1;
                try {
                    RebuildPlan(false);
                    RenderWizard();
                }
                catch (OperationCanceledException exception) {
                    allProjectAssets = previousScope;
                    scope.SetValueWithoutNotify(scope.choices[previousScope ? 1 : 0]);
                    statusLabel.text = exception.Message;
                }
            });
            foreach (OptimizerStep step in Enum.GetValues(typeof(OptimizerStep))) {
                var button = this.Q<Button>(step.ToString());
                stepButtons[step] = button;
                button.clicked += () => SetStep(step);
            }
        }

        private void AnalyzeOnly() {
            try {
                BuildTarget target = GetSelectedBuildTarget();
                currentAnalysis = BuildAssetAnalyzer.AnalyzeEnabledBuildScenes(target);
                lastBuildSizeBytes = 0;
                statusLabel.text = $"{currentAnalysis.StatusMessage} | Target: {target}";
                RebuildPlan();
                RenderAnalysis();
                RenderWizard();
            }
            catch (OperationCanceledException exception) {
                statusLabel.text = exception.Message;
            }
            catch (Exception exception) {
                statusLabel.text = exception.Message;
                Logger.CreateError(nameof(BuildOptimizerView), "Build analysis failed", exception.Message);
            }
        }

        private void BuildAndAnalyze() {
            try {
                if (TryBuildWithExtension()) {
                    return;
                }

                BuildTarget target = GetSelectedBuildTarget();
                switch (target) {
                    case BuildTarget.WebGL:
                        BuildAndAnalyzeWebGL();
                        break;
                    case BuildTarget.Android:
                        BuildAndAnalyzeAndroid();
                        break;
                    default:
                        throw new InvalidOperationException($"Build Optimizer does not have a build pipeline for current target: {target}");
                }
            }
            catch (OperationCanceledException exception) {
                statusLabel.text = exception.Message;
            }
            catch (Exception exception) {
                statusLabel.text = exception.Message;
                Logger.CreateError(nameof(BuildOptimizerView), "Build and analysis failed", exception.Message);
            }
        }

        private bool TryBuildWithExtension() {
            foreach (IToolkitBuildSettingsExtension extension in ToolkitExtensions.AvailableBuildSettingsExtensions) {
                MethodInfo method = extension.GetType().GetMethod(
                    "TryBuildAndAnalyze",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(Action<string>) },
                    null);

                if (method == null || method.ReturnType != typeof(bool)) {
                    continue;
                }

                if (method.Invoke(extension, new object[] { new Action<string>(message => statusLabel.text = message) }) is bool handled && handled) {
                    return true;
                }
            }

            return false;
        }

        private void BuildAndAnalyzeWebGL() {
            string buildPath = GetBuildFilePath();
            EditorUserBuildSettings.SetBuildLocation(BuildTarget.WebGL, buildPath);

            BuildPlayerOptions options = GetBuildPlayerOptions();
            options.locationPathName = buildPath;
            options.target = BuildTarget.WebGL;

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded) {
                statusLabel.text = $"Build failed: {report.summary.result}";
                return;
            }

            CleanBuildOutputArtifacts(buildPath);
            string outputPath = ApplyBuildExportFormat(buildPath);
            RenderBuildAnalysis(outputPath, BuildTarget.WebGL);
            EditorUtility.RevealInFinder(outputPath);
        }

        private void BuildAndAnalyzeAndroid() {
            string outputPath = BuildAutomationView.GetAndroidBuildFilePath();
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            if (BuildAutomationView.GetAndroidCleanOutputBeforeBuild() && File.Exists(outputPath)) {
                File.Delete(outputPath);
            }

            bool previousBuildAppBundle = EditorUserBuildSettings.buildAppBundle;
            try {
                EditorUserBuildSettings.buildAppBundle = BuildAutomationView.GetAndroidBuildFormat() == AndroidBuildFormat.AAB;
                EditorUserBuildSettings.SetBuildLocation(BuildTarget.Android, outputPath);

                BuildPlayerOptions options = GetBuildPlayerOptions();
                options.locationPathName = outputPath;
                options.target = BuildTarget.Android;
                if (BuildAutomationView.GetAndroidDevelopmentBuild() || BuildAutomationView.GetAndroidScriptDebugging()) {
                    options.options |= BuildOptions.Development;
                }
                if (BuildAutomationView.GetAndroidScriptDebugging()) {
                    options.options |= BuildOptions.AllowDebugging;
                }

                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded) {
                    statusLabel.text = $"Build failed: {report.summary.result}";
                    return;
                }

                RenderBuildAnalysis(outputPath, BuildTarget.Android);
                EditorUtility.RevealInFinder(outputPath);
            }
            finally {
                EditorUserBuildSettings.buildAppBundle = previousBuildAppBundle;
            }
        }

        private void RenderBuildAnalysis(string outputPath, BuildTarget target) {
            long buildSize = GetOutputSizeBytes(outputPath);
            currentAnalysis = BuildAssetAnalyzer.AnalyzeEnabledBuildScenes(target, buildSize);
            lastBuildSizeBytes = buildSize;
            statusLabel.text = $"{currentAnalysis.StatusMessage} | Target: {target} | Build: {BuildAssetAnalyzer.FormatBytes(lastBuildSizeBytes)}";
            RebuildPlan();
            RenderAnalysis();
            RenderWizard();
        }

        private void ApplySelectedOptimization() => ApplySelectedOptimization(null);

        private void ApplySelectedOptimization(BuildAssetCategory? category) {
            if (!currentPlan.SelectedCandidates.Any(candidate => !category.HasValue || candidate.Asset.Category == category.Value)) {
                wizardStatusLabel.text = "No selected assets to optimize.";
                return;
            }

            bool confirmed = PrimeEditorDialog.Confirm(
                "PrimeSDK Asset Optimization",
                "This will change import settings for selected assets under Assets/.\n\nPackages/ assets are never modified.",
                "Apply",
                "Cancel"
            );
            if (!confirmed) {
                return;
            }

            try {
                BuildAssetOptimizationResult result = BuildAssetAnalyzer.ApplyOptimization(currentPlan, profile, category, GetSelectedBuildTarget());
                statusLabel.text = result.StatusMessage;
                if (result.Canceled) return;
                if (currentAnalysis != null) {
                    currentAnalysis = BuildAssetAnalyzer.AnalyzeEnabledBuildScenes(GetSelectedBuildTarget());
                }
                RebuildPlan();
                RenderAnalysis();
                RenderWizard();
            }
            catch (OperationCanceledException exception) {
                statusLabel.text = exception.Message;
            }
            catch (Exception exception) {
                statusLabel.text = exception.Message;
                Logger.CreateError(nameof(BuildOptimizerView), "Asset optimization failed", exception.Message);
            }
        }

        private void OpenReportsFolder() {
            string reportsFolder = BuildAssetAnalyzer.ReportsFolder;
            Directory.CreateDirectory(reportsFolder);
            EditorUtility.RevealInFinder(reportsFolder + Path.AltDirectorySeparatorChar);
        }

        private void RebuildPlan(bool keepSelection = true) {
            var selection = keepSelection
                ? currentPlan.AllCandidates.ToDictionary(candidate => candidate.Asset.Path, candidate => candidate.Selected)
                : null;
            currentPlan = allProjectAssets
                ? BuildAssetAnalyzer.CreateAllAssetsOptimizationPlan(profile, GetSelectedBuildTarget())
                : BuildAssetAnalyzer.CreateOptimizationPlan(currentAnalysis, profile);
            if (selection != null) {
                foreach (var candidate in currentPlan.AllCandidates) {
                    if (selection.TryGetValue(candidate.Asset.Path, out bool selected)) candidate.Selected = selected;
                }
            }
        }

        private void RenderEmptyState() {
            summaryCards.Clear();
            summaryCards.Add(CreateSummaryCard("Build Size", "No build", "Run Build & Analyze"));
            summaryCards.Add(CreateSummaryCard("Tracked Assets", "0", "No snapshot"));
            summaryCards.Add(CreateSummaryCard("Estimated Assets", "0 B", "No analysis"));

            categoryContainer.Clear();
            topAssetsContainer.Clear();
            this.Q("NoBreakdown").style.display = DisplayStyle.Flex;
            this.Q("NoTopAssets").style.display = DisplayStyle.Flex;
        }

        private void RenderAnalysis() {
            if (currentAnalysis == null) {
                RenderEmptyState();
                return;
            }

            this.Q("NoBreakdown").style.display = DisplayStyle.None;
            this.Q("NoTopAssets").style.display = DisplayStyle.None;
            summaryCards.Clear();
            summaryCards.Add(CreateSummaryCard("Build Size", lastBuildSizeBytes > 0 ? BuildAssetAnalyzer.FormatBytes(lastBuildSizeBytes) : "Not built", lastBuildSizeBytes > 0 ? "Export output" : "Analysis only"));
            summaryCards.Add(CreateSummaryCard("Tracked Assets", currentAnalysis.Assets.Count.ToString(), "Build scene dependencies"));
            summaryCards.Add(CreateSummaryCard("Estimated Assets", BuildAssetAnalyzer.FormatBytes(currentAnalysis.TotalSizeBytes), "Target importer estimate"));

            Dictionary<BuildAssetCategory, List<BuildAssetInfo>> byCategory = currentAnalysis.Assets
                .GroupBy(asset => asset.Category)
                .ToDictionary(group => group.Key, group => group.ToList());

            categoryContainer.Clear();
            foreach (BuildAssetCategory category in Enum.GetValues(typeof(BuildAssetCategory))) {
                byCategory.TryGetValue(category, out List<BuildAssetInfo> assets);
                assets ??= new List<BuildAssetInfo>();
                long bytes = assets.Sum(asset => asset.SizeBytes);
                categoryContainer.Add(CreateCategoryRow(category.ToString(), assets.Count, bytes, currentAnalysis.TotalSizeBytes));
            }

            topAssetsContainer.Clear();
            foreach (BuildAssetInfo asset in currentAnalysis.Assets.Take(TopAssetCount)) {
                topAssetsContainer.Add(CreateAssetRow(asset));
            }
        }

        private void RenderWizard() {
            wizardContainer.Clear();
            UpdateStepButtons();
            wizardStatusLabel.text = GetWizardStatus();
            VisualElement body = wizardContainer;

            switch (currentStep) {
                case OptimizerStep.Overview: RenderOptimizationOverview(body); break;
                case OptimizerStep.Textures: RenderTexturesStep(body); break;
                case OptimizerStep.Audio: RenderAudioStep(body); break;
                case OptimizerStep.Models: RenderModelsStep(body); break;
                case OptimizerStep.Materials: RenderMaterialsStep(body); break;
                case OptimizerStep.Apply: RenderApplyStep(body); break;
            }

            this.Q<Button>("Back").SetEnabled(currentStep != OptimizerStep.Overview);
            this.Q<Button>("Next").SetEnabled(currentStep != OptimizerStep.Apply);
            this.Q<Label>("CurrentStep").text = GetStepName(currentStep);
        }

        private void RenderOptimizationOverview(VisualElement body) {
            var view = VisualTreeReference.LoadVisualTree("PrimeOptimizerOverview").CloneTree();
            var cards = view.Q("Cards");
            cards.Add(CreateSummaryCard("Textures", currentPlan.Textures.Count.ToString(), BuildAssetAnalyzer.FormatBytes(BuildAssetAnalyzer.GetCandidatesSize(currentPlan.Textures))));
            cards.Add(CreateSummaryCard("Audio", currentPlan.Audio.Count.ToString(), BuildAssetAnalyzer.FormatBytes(BuildAssetAnalyzer.GetCandidatesSize(currentPlan.Audio))));
            cards.Add(CreateSummaryCard("Models", currentPlan.Models.Count.ToString(), BuildAssetAnalyzer.FormatBytes(BuildAssetAnalyzer.GetCandidatesSize(currentPlan.Models))));
            cards.Add(CreateSummaryCard("Materials", currentPlan.Materials.Count.ToString(), BuildAssetAnalyzer.FormatBytes(BuildAssetAnalyzer.GetCandidatesSize(currentPlan.Materials))));

            bool analysisRequired = currentAnalysis == null && !allProjectAssets;
            view.Q("AnalysisRequired").style.display = analysisRequired ? DisplayStyle.Flex : DisplayStyle.None;
            view.Q("ReviewSettings").style.display = analysisRequired ? DisplayStyle.None : DisplayStyle.Flex;
            body.Add(view);
        }

        private void RenderTexturesStep(VisualElement body) {
            body.Add(CreateCandidateHeader("Optimize Textures", currentPlan.Textures));

            var settings = VisualTreeReference.LoadVisualTree("PrimeOptimizerTextures").CloneTree();
            body.Add(settings);
            BindValue(settings.Q<Toggle>("OptimizeTextures"), profile.OptimizeTextures, value => ChangeFilter(profile.OptimizeTextures, value, selected => profile.OptimizeTextures = selected));
            BindSize(settings.Q<DropdownField>("TextureMaxSize"), profile.TextureMaxSize, new[] { 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384 }, value => ChangeFilter(profile.TextureMaxSize, value, selected => profile.TextureMaxSize = selected));
            BindValue(settings.Q<Toggle>("TextureOverrideMaxSize"), profile.TextureOverrideMaxSize, value => profile.TextureOverrideMaxSize = value);
            BindValue(settings.Q<Toggle>("TextureGenerateMipMaps"), profile.TextureGenerateMipMaps, value => profile.TextureGenerateMipMaps = value);
            BindValue(settings.Q<Toggle>("TextureOverrideGenerateMipMaps"), profile.TextureOverrideGenerateMipMaps, value => profile.TextureOverrideGenerateMipMaps = value);
            BindEnum(settings.Q<EnumField>("TextureCompression"), profile.TextureCompression, value => profile.TextureCompression = (TextureImporterCompression)value);
            BindValue(settings.Q<Toggle>("TextureUseCrunchCompression"), profile.TextureUseCrunchCompression, value => profile.TextureUseCrunchCompression = value);
            BindValue(settings.Q<SliderInt>("TextureCompressionQuality"), profile.TextureCompressionQuality, value => profile.TextureCompressionQuality = value);
            BindEnum(settings.Q<EnumField>("TextureResizeAlgorithm"), profile.TextureResizeAlgorithm, value => profile.TextureResizeAlgorithm = (TextureResizeAlgorithm)value);
            BindEnum(settings.Q<EnumField>("TextureFormat"), profile.TextureFormat, value => profile.TextureFormat = (TextureImporterFormat)value);
            BindFlags(settings.Q<EnumFlagsField>("TextureExtensions"), profile.TextureExtensions, value => ChangeFilter(profile.TextureExtensions, (OptimizerTextureExtensions)value, selected => profile.TextureExtensions = selected));
            BindFlags(settings.Q<EnumFlagsField>("TextureImporterTypes"), profile.TextureImporterTypes, value => ChangeFilter(profile.TextureImporterTypes, (OptimizerTextureImporterTypes)value, selected => profile.TextureImporterTypes = selected));
            BindValue(settings.Q<Toggle>("TextureExcludeFolders"), profile.TextureExcludeFolders, value => ChangeFilter(profile.TextureExcludeFolders, value, selected => profile.TextureExcludeFolders = selected));
            BindValue(settings.Q<Toggle>("TextureResizeSourceFiles"), profile.TextureResizeSourceFiles, value => profile.TextureResizeSourceFiles = value);
            BindValue(settings.Q<Toggle>("TextureSkipResizeIfReadWrite"), profile.TextureSkipResizeIfReadWrite, value => profile.TextureSkipResizeIfReadWrite = value);

            body.Add(CreateSelectionRow(currentPlan.Textures, "Textures", BuildAssetCategory.Texture));
            body.Add(CreateCandidateList(currentPlan.Textures));
        }

        private void RenderAudioStep(VisualElement body) {
            body.Add(CreateCandidateHeader("Optimize Audio", currentPlan.Audio));

            var settings = VisualTreeReference.LoadVisualTree("PrimeOptimizerAudio").CloneTree();
            body.Add(settings);
            BindValue(settings.Q<Toggle>("OptimizeAudio"), profile.OptimizeAudio, value => ChangeFilter(profile.OptimizeAudio, value, selected => profile.OptimizeAudio = selected));
            BindValue(settings.Q<Toggle>("AudioForceToMono"), profile.AudioForceToMono, value => profile.AudioForceToMono = value);
            BindValue(settings.Q<Toggle>("AudioOverrideForceToMono"), profile.AudioOverrideForceToMono, value => profile.AudioOverrideForceToMono = value);
            BindValue(settings.Q<Toggle>("AudioLoadInBackground"), profile.AudioLoadInBackground, value => profile.AudioLoadInBackground = value);
            BindValue(settings.Q<Toggle>("AudioOverrideLoadInBackground"), profile.AudioOverrideLoadInBackground, value => profile.AudioOverrideLoadInBackground = value);
            BindValue(settings.Q<Toggle>("AudioPreloadAudioData"), profile.AudioPreloadAudioData, value => profile.AudioPreloadAudioData = value);
            BindValue(settings.Q<Toggle>("AudioOverridePreloadAudioData"), profile.AudioOverridePreloadAudioData, value => profile.AudioOverridePreloadAudioData = value);
            BindEnum(settings.Q<EnumField>("AudioLoadType"), profile.AudioLoadType, value => profile.AudioLoadType = (AudioClipLoadType)value);
            BindEnum(settings.Q<EnumField>("AudioCompressionFormat"), profile.AudioCompressionFormat, value => profile.AudioCompressionFormat = (AudioCompressionFormat)value);
            BindValue(settings.Q<Slider>("AudioQuality"), profile.AudioQuality, value => profile.AudioQuality = value);
            BindEnum(settings.Q<EnumField>("AudioSampleRateSetting"), profile.AudioSampleRateSetting, value => profile.AudioSampleRateSetting = (AudioSampleRateSetting)value);
            BindFlags(settings.Q<EnumFlagsField>("AudioExtensions"), profile.AudioExtensions, value => ChangeFilter(profile.AudioExtensions, (OptimizerAudioExtensions)value, selected => profile.AudioExtensions = selected));

            body.Add(CreateSelectionRow(currentPlan.Audio, "Audio", BuildAssetCategory.Audio));
            body.Add(CreateCandidateList(currentPlan.Audio));
        }

        private void RenderModelsStep(VisualElement body) {
            body.Add(CreateCandidateHeader("Optimize Models", currentPlan.Models));

            var settings = VisualTreeReference.LoadVisualTree("PrimeOptimizerModels").CloneTree();
            body.Add(settings);
            BindValue(settings.Q<Toggle>("OptimizeModels"), profile.OptimizeModels, value => ChangeFilter(profile.OptimizeModels, value, selected => profile.OptimizeModels = selected));
            BindEnum(settings.Q<EnumField>("ModelMeshCompression"), profile.ModelMeshCompression, value => profile.ModelMeshCompression = (ModelImporterMeshCompression)value);
            BindValue(settings.Q<Toggle>("ModelOverrideMeshCompression"), profile.ModelOverrideMeshCompression, value => profile.ModelOverrideMeshCompression = value);
            BindValue(settings.Q<Toggle>("ModelDisableReadWrite"), profile.ModelDisableReadWrite, value => profile.ModelDisableReadWrite = value);
            BindValue(settings.Q<Toggle>("ModelOptimizeMesh"), profile.ModelOptimizeMesh, value => profile.ModelOptimizeMesh = value);

            body.Add(CreateSelectionRow(currentPlan.Models, "Models", BuildAssetCategory.Model));
            body.Add(CreateCandidateList(currentPlan.Models));
        }

        private void RenderMaterialsStep(VisualElement body) {
            body.Add(CreateCandidateHeader("Optimize Materials", currentPlan.Materials));

            var settings = VisualTreeReference.LoadVisualTree("PrimeOptimizerMaterials").CloneTree();
            body.Add(settings);
            BindValue(settings.Q<Toggle>("OptimizeMaterials"), profile.OptimizeMaterials, value => ChangeFilter(profile.OptimizeMaterials, value, selected => profile.OptimizeMaterials = selected));
            BindValue(settings.Q<Toggle>("MaterialEnableGPUInstancing"), profile.MaterialEnableGPUInstancing, value => profile.MaterialEnableGPUInstancing = value);
            BindValue(settings.Q<Toggle>("MaterialOverrideGPUInstancing"), profile.MaterialOverrideGPUInstancing, value => profile.MaterialOverrideGPUInstancing = value);
            BindValue(settings.Q<Toggle>("MaterialChangeShaders"), profile.MaterialChangeShaders, value => profile.MaterialChangeShaders = value);
            BindValue(settings.Q<TextField>("MaterialOldShader"), profile.MaterialOldShader, value => profile.MaterialOldShader = value);
            BindValue(settings.Q<TextField>("MaterialNewShader"), profile.MaterialNewShader, value => profile.MaterialNewShader = value);

            body.Add(CreateSelectionRow(currentPlan.Materials, "Materials", BuildAssetCategory.Material));
            body.Add(CreateCandidateList(currentPlan.Materials));
        }

        private void RenderApplyStep(VisualElement body) {
            var view = VisualTreeReference.LoadVisualTree("PrimeOptimizerApply").CloneTree();
            var selected = currentPlan.SelectedCandidates.ToList();
            view.Q("CandidateHeader").Add(CreateCandidateHeader("Apply Optimization", selected));
            var apply = view.Q<Button>("ApplySelected");
            apply.text = $"Apply to {selected.Count} Assets";
            apply.SetEnabled(selected.Count > 0);
            apply.clicked += ApplySelectedOptimization;
            view.Q("Candidates").Add(CreateCandidateList(selected));
            body.Add(view);
        }

        private static VisualElement CreateCandidateHeader(string title, IReadOnlyCollection<BuildAssetOptimizationCandidate> candidates) {
            var panel = VisualTreeReference.LoadVisualTree("PrimeOptimizerCandidateHeader").CloneTree();
            panel.Q<Label>("Title").text = title;
            int selected = candidates.Count(candidate => candidate.Selected);
            long totalBytes = BuildAssetAnalyzer.GetCandidatesSize(candidates);
            panel.Q<Label>("Stats").text = $"Found: {candidates.Count}     Total: {BuildAssetAnalyzer.FormatBytes(totalBytes)}     Selected: {selected}";
            return panel;
        }

        private VisualElement CreateSelectionRow(List<BuildAssetOptimizationCandidate> candidates, string label, BuildAssetCategory category) {
            var row = VisualTreeReference.LoadVisualTree("PrimeOptimizerSelection").CloneTree();
            row.Q<Button>("SelectAll").clicked += () => SelectCandidates(candidates, true);
            row.Q<Button>("SelectNone").clicked += () => SelectCandidates(candidates, false);
            row.Q<Button>("SelectLarge").clicked += () => {
                foreach (BuildAssetOptimizationCandidate candidate in candidates) {
                    candidate.Selected = candidate.Asset.SizeBytes > 100 * 1024;
                }
                RenderWizard();
            };
            var apply = row.Q<Button>("ApplyCategory");
            apply.text = $"Apply {label}";
            apply.SetEnabled(candidates.Any(candidate => candidate.Selected));
            apply.clicked += () => ApplySelectedOptimization(category);
            return row;
        }

        private VisualElement CreateCandidateList(IReadOnlyList<BuildAssetOptimizationCandidate> candidates) {
            var view = VisualTreeReference.LoadVisualTree("PrimeOptimizerCandidateList").CloneTree();
            var list = view.Q<ListView>("Candidates");
            bool empty = candidates.Count == 0;
            view.Q("Empty").style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
            list.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
            if (empty) return view;

            var template = VisualTreeReference.LoadVisualTree("PrimeOptimizerCandidate");
            list.makeItem = () => {
                var row = template.CloneTree();
                row.Q<Toggle>("Selected").RegisterValueChangedCallback(evt => {
                    var candidate = (BuildAssetOptimizationCandidate)row.userData;
                    candidate.Selected = evt.newValue;
                    wizardStatusLabel.text = GetWizardStatus();
                    wizardContainer.Q<Button>("ApplyCategory")?.SetEnabled(candidates.Any(item => item.Selected));
                    var apply = wizardContainer.Q<Button>("ApplySelected");
                    if (apply != null) {
                        int count = currentPlan.SelectedCandidates.Count();
                        apply.text = $"Apply to {count} Assets";
                        apply.SetEnabled(count > 0);
                    }
                });
                return row;
            };
            list.bindItem = (row, index) => {
                var candidate = candidates[index];
                row.userData = candidate;
                row.Q<Toggle>("Selected").SetValueWithoutNotify(candidate.Selected);
                row.Q<Label>("Size").text = BuildAssetAnalyzer.FormatBytes(candidate.Asset.SizeBytes);
                row.Q<Label>("Category").text = candidate.Asset.Category.ToString();
                var path = row.Q<Label>("Path");
                path.text = candidate.Asset.Path;
                path.tooltip = candidate.Asset.Path;
            };
            list.itemsSource = candidates as System.Collections.IList ?? candidates.ToList();
            list.style.height = Mathf.Min(candidates.Count, 12) * list.fixedItemHeight;
            return view;
        }

        private void SelectCandidates(IEnumerable<BuildAssetOptimizationCandidate> candidates, bool selected) {
            foreach (BuildAssetOptimizationCandidate candidate in candidates) {
                candidate.Selected = selected;
            }
            RenderWizard();
        }

        private void SetStep(OptimizerStep step) {
            currentStep = step;
            RenderWizard();
        }

        private void ChangeFilter<T>(T previous, T value, Action<T> set) {
            set(value);
            try {
                RebuildPlan();
            }
            catch (OperationCanceledException exception) {
                set(previous);
                statusLabel.text = exception.Message;
            }
            RenderWizard();
        }

        private OptimizerStep GetPreviousStep() {
            return currentStep == OptimizerStep.Overview ? OptimizerStep.Overview : (OptimizerStep)((int)currentStep - 1);
        }

        private OptimizerStep GetNextStep() {
            return currentStep == OptimizerStep.Apply ? OptimizerStep.Apply : (OptimizerStep)((int)currentStep + 1);
        }

        private void UpdateStepButtons() {
            foreach (KeyValuePair<OptimizerStep, Button> pair in stepButtons) {
                pair.Value.EnableInClassList("prime-optimizer-active-step", pair.Key == currentStep);
            }
        }

        private string GetWizardStatus() {
            int selected = currentPlan.SelectedCandidates.Count();
            int total = currentPlan.AllCandidates.Count();
            return currentAnalysis == null && !allProjectAssets
                ? "No analysis data. Optimization candidates will appear after analysis."
                : $"Optimization candidates: {total} | Selected: {selected}";
        }

        private static string GetStepName(OptimizerStep step) {
            return step switch {
                OptimizerStep.Overview => "1 Overview",
                OptimizerStep.Textures => "2 Textures",
                OptimizerStep.Audio => "3 Audio",
                OptimizerStep.Models => "4 Models",
                OptimizerStep.Materials => "5 Materials",
                OptimizerStep.Apply => "6 Apply",
                _ => step.ToString()
            };
        }

        private static void BindValue<T>(BaseField<T> field, T value, Action<T> changed) {
            field.SetValueWithoutNotify(value);
            field.RegisterValueChangedCallback(evt => changed(evt.newValue));
        }

        private static void BindEnum(EnumField field, Enum value, Action<Enum> changed) {
            field.Init(value);
            BindValue(field, value, changed);
        }

        private static void BindFlags(EnumFlagsField field, Enum value, Action<Enum> changed) {
            field.Init(value);
            BindValue(field, value, changed);
        }

        private static void BindSize(DropdownField field, int value, IReadOnlyList<int> options, Action<int> changed) {
            List<string> labels = options.Select(option => option.ToString()).ToList();
            field.choices = labels;
            BindValue(field, labels.Contains(value.ToString()) ? value.ToString() : labels[0], text => changed(int.Parse(text)));
        }

        private static VisualElement CreateSummaryCard(string title, string value, string detail) {
            var card = VisualTreeReference.LoadVisualTree("PrimeOptimizerSummaryCard").CloneTree();
            card.AddToClassList("prime-optimizer-summary-item");
            card.Q<Label>("Title").text = title;
            card.Q<Label>("Value").text = value;
            card.Q<Label>("Detail").text = detail;
            return card;
        }

        private static VisualElement CreateCategoryRow(string name, int count, long bytes, long totalBytes) {
            var row = VisualTreeReference.LoadVisualTree("PrimeOptimizerBreakdownRow").CloneTree();
            row.Q<Label>("Category").text = name;
            row.Q<Label>("Count").text = count.ToString();
            row.Q<Label>("Size").text = BuildAssetAnalyzer.FormatBytes(bytes);
            float percent = totalBytes <= 0 ? 0f : bytes / (float)totalBytes;
            row.Q("Progress").style.width = Length.Percent(Mathf.Clamp01(percent) * 100f);
            return row;
        }

        private static VisualElement CreateAssetRow(BuildAssetInfo asset) {
            var row = VisualTreeReference.LoadVisualTree("PrimeOptimizerAssetRow").CloneTree();
            row.Q<Label>("Size").text = BuildAssetAnalyzer.FormatBytes(asset.SizeBytes);
            row.Q<Label>("Category").text = asset.Category.ToString();
            var path = row.Q<Label>("Path");
            path.text = asset.Path;
            path.tooltip = asset.Path;
            return row;
        }

        private static string GetBuildFilePath() {
            string defaultBuildsFolder = Path.Combine(PackageTools.ProjectPath, Naming.Builds).NormalizePath();
            string buildsFolder = PackageTools.GetPrefsString(CurrentBuildsFolderPathKey, defaultBuildsFolder);
            DirectoryInfo buildsDirectory = new(buildsFolder);
            if (!buildsDirectory.Exists) {
                buildsDirectory.Create();
            }

            string defaultProjectName = PlayerSettings.productName.ToSafeFileName("build");
            string defaultFileName = $"{defaultProjectName}[#NUMBER]-primeSDK[#VERSION]";
            string fileName = PackageTools.GetPrefsString(CurrentBuildFileNameKey, defaultFileName);
            int versionHandle = buildsDirectory.GetFileSystemInfos().Count() + 1;
            fileName = fileName.Replace("#NUMBER", versionHandle.ToString());
            fileName = fileName.Replace("#VERSION", PrimeSDK.Version);

            string buildDirectoryPath = Path.Combine(buildsDirectory.FullName, fileName).NormalizePath();
            Directory.CreateDirectory(buildDirectoryPath);
            return buildDirectoryPath;
        }

        private static BuildPlayerOptions GetBuildPlayerOptions() {
            Type defaultBuildMethodsType = typeof(BuildPlayerWindow.DefaultBuildMethods);
            MethodInfo getBuildPlayerOptionsInternalMethod = defaultBuildMethodsType.GetMethod(
                name: "GetBuildPlayerOptionsInternal",
                bindingAttr: BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: new[] { typeof(bool), typeof(BuildPlayerOptions) },
                modifiers: null
            );

            if (getBuildPlayerOptionsInternalMethod != null) {
                return (BuildPlayerOptions)getBuildPlayerOptionsInternalMethod.Invoke(null, new object[] { false, new BuildPlayerOptions() });
            }
            throw new InvalidOperationException("Failed to get BuildPlayerOptions");
        }

        private static BuildExportFormat GetCurrentBuildExportFormat() {
            string valueName = PackageTools.GetPrefsString(CurrentBuildExportFormatKey);
            return valueName.ToEnumOrDefault<BuildExportFormat>();
        }

        private static BuildTarget GetSelectedBuildTarget() {
            return BuildAutomationView.ResolvePipelineTarget(BuildAutomationView.GetCurrentPipeline());
        }

        private static string ApplyBuildExportFormat(string buildFolderPath) {
            return GetCurrentBuildExportFormat() switch {
                BuildExportFormat.UncompressedZip => CompressFolder(buildFolderPath, true),
                _ => buildFolderPath
            };
        }

        private static void CleanBuildOutputArtifacts(string folderPath) {
            foreach (string filePath in Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories)) {
                if (IsBuildOutputArtifactIgnored(filePath)) {
                    File.Delete(filePath);
                }
            }
        }

        private static bool IsBuildOutputArtifactIgnored(string filePath) {
            return Path.GetFileName(filePath).EndsWith("~", StringComparison.Ordinal);
        }

        private static long GetOutputSizeBytes(string outputPath) {
            if (File.Exists(outputPath)) {
                return new FileInfo(outputPath).Length;
            }

            if (!Directory.Exists(outputPath)) {
                return 0;
            }

            long sizeBytes = 0;
            foreach (string filePath in Directory.EnumerateFiles(outputPath, "*", SearchOption.AllDirectories)) {
                if (IsBuildOutputArtifactIgnored(filePath)) {
                    continue;
                }
                sizeBytes += new FileInfo(filePath).Length;
            }
            return sizeBytes;
        }

        private static string CompressFolder(string folderPath, bool deleteFolder) {
            string zipPath = folderPath + ".zip";
            if (File.Exists(zipPath)) {
                File.Delete(zipPath);
            }

            using ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            foreach (string filePath in Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories)) {
                if (IsBuildOutputArtifactIgnored(filePath)) {
                    continue;
                }

                string relativePath = Path.GetRelativePath(folderPath, filePath).NormalizePath();
                archive.CreateEntryFromFile(filePath, relativePath, System.IO.Compression.CompressionLevel.NoCompression);
            }

            if (deleteFolder) {
                Directory.Delete(folderPath, true);
            }
            return zipPath;
        }

    }

}
