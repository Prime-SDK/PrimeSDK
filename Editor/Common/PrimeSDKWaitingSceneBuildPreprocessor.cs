using PrimeGames.SDK.Common;
using PrimeGames.SDK.SourceGenerator;
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace PrimeGames.SDK.Editor {

    [InitializeOnLoad]
    internal sealed class PrimeSDKWaitingSceneBuildPreprocessor : IPreprocessBuildWithReport {

        private const string AutoWaitPropertyName = "AutoWaitInitializationSDK";

        static PrimeSDKWaitingSceneBuildPreprocessor() {
            EditorApplication.delayCall += EnsureWaitingSceneForEditor;
        }

        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report) {
            SyncWaitingScene(IsAutoWaitInitializationEnabled(useBuildConfiguration: true));
        }

        public static void SyncWaitingScene(bool enabled) {
            if (enabled) {
                EnsureWaitingSceneFirst();
            }
            else {
                RemoveWaitingScene();
            }
        }

        private static void EnsureWaitingSceneForEditor() {
            bool editorEnabled = IsAutoWaitInitializationEnabled(useBuildConfiguration: false);
            bool buildEnabled = IsAutoWaitInitializationEnabled(useBuildConfiguration: true);
            SyncWaitingScene(editorEnabled || buildEnabled);
        }

        private static void EnsureWaitingSceneFirst() {
            string scenePath = PrimeSDKRuntimeBootstrap.WaitingScenePackagePath;
            SceneAsset waitingScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            if (waitingScene == null) {
                Logger.CreateWarning(nameof(PrimeSDKWaitingSceneBuildPreprocessor), scenePath, "not found");
                return;
            }

            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            EditorBuildSettingsScene[] normalizedScenes = new[] { new EditorBuildSettingsScene(scenePath, true) }
                .Concat(scenes.Where(scene => !string.Equals(scene.path, scenePath, StringComparison.OrdinalIgnoreCase)))
                .ToArray();

            bool alreadyFirst = scenes.Length > 0
                && string.Equals(scenes[0].path, scenePath, StringComparison.OrdinalIgnoreCase)
                && scenes.Count(scene => string.Equals(scene.path, scenePath, StringComparison.OrdinalIgnoreCase)) == 1
                && scenes[0].enabled;
            if (alreadyFirst) {
                return;
            }

            EditorBuildSettings.scenes = normalizedScenes;
            Logger.CreateText(nameof(PrimeSDKWaitingSceneBuildPreprocessor), "Moved", scenePath, "to first build scene");
        }

        private static void RemoveWaitingScene() {
            string scenePath = PrimeSDKRuntimeBootstrap.WaitingScenePackagePath;
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            EditorBuildSettingsScene[] normalizedScenes = scenes
                .Where(scene => !string.Equals(scene.path, scenePath, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (normalizedScenes.Length == scenes.Length) {
                return;
            }

            EditorBuildSettings.scenes = normalizedScenes;
            Logger.CreateText(nameof(PrimeSDKWaitingSceneBuildPreprocessor), "Removed", scenePath, "from build scenes");
        }

        private static bool IsAutoWaitInitializationEnabled(bool useBuildConfiguration) {
            try {
                PreferencesReader preferencesReader = PreferencesReader.CreateReader();
                string configurationName = useBuildConfiguration
                    ? preferencesReader.GetBuildConfigurationName()
                    : preferencesReader.GetEditorConfigurationName();
                Configuration configuration = ExternalMapping.CreateConfigurationInstance(configurationName);
                if (configuration == null) {
                    return false;
                }

                Type providerType = ExternalMapping.GetProviderType(configuration.BootstrapProviderName, typeof(IBootstrap));
                if (providerType == null) {
                    return false;
                }

                Type interfaceType = ExternalMapping.GetProviderInterface(providerType, typeof(IBootstrap));
                Type rootType = ExternalMapping.GetRootInterface(interfaceType);
                bool returnDefault = !preferencesReader.IsOverrideModuleEnabled(configurationName, rootType?.Name ?? nameof(IBootstrap));
                object providerConfiguration = MainFactory.GetProviderConfiguration(preferencesReader, configurationName, providerType, returnDefault);
                PropertyInfo property = providerConfiguration?.GetType().GetProperty(AutoWaitPropertyName, BindingFlags.Instance | BindingFlags.Public);
                return property?.GetValue(providerConfiguration) is bool enabled && enabled;
            }
            catch (Exception exception) {
                Logger.CreateError(nameof(PrimeSDKWaitingSceneBuildPreprocessor), nameof(IsAutoWaitInitializationEnabled), exception);
                return false;
            }
        }

    }

}
