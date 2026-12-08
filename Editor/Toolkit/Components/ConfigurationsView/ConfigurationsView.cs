using PrimeGames.SDK.Common;
using PrimeGames.SDK.SourceGenerator;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {

    internal partial class ConfigurationsView : VisualElement {

        private readonly ConfigurationInspector configurationInspector;

        public ConfigurationsView(ConfigurationInspector configurationInspector) {
            this.configurationInspector = configurationInspector;
            VisualTreeAsset asset = VisualTreeReference.LoadVisualTree(nameof(ConfigurationsView));
            asset.CloneTree(this);
            style.flexGrow = 1;

            InitializeConfigurationSettings();
            InitializeConfigurations();
        }

        private VisualElement ContentContainer => this.Q<VisualElement>("ContentContainer");
        private List<HorizontalCard> HorizontalCards { get; } = new();
        private DropdownField EditorConfiguration => this.Q<DropdownField>("EditorConfiguration");
        private DropdownField BuildConfiguration => this.Q<DropdownField>("BuildConfiguration");

        private string SelectedConfigurationName {
            get => PackageTools.GetPrefsString(nameof(SelectedConfigurationName), "EditorConfiguration");
            set => PackageTools.SetPrefsString(nameof(SelectedConfigurationName), value);
        }

        private string EditorConfigurationName {
            get {
                PreferencesEditor preferencesEditor = PreferencesEditor.CreateEditor();
                string configurationName = preferencesEditor.GetEditorConfigurationName();
                return IsVisibleConfigurationName(configurationName) ? configurationName : "EditorConfiguration";
            }
            set {
                PreferencesEditor preferencesEditor = PreferencesEditor.CreateEditor();
                preferencesEditor.SetEditorConfigurationName(value);
            }
        }

        private string BuildConfigurationName {
            get {
                PreferencesEditor preferencesEditor = PreferencesEditor.CreateEditor();
                string configurationName = preferencesEditor.GetBuildConfigurationName();
                return IsVisibleConfigurationName(configurationName) ? configurationName : "FallbackConfiguration";
            }
            set {
                PreferencesEditor preferencesEditor = PreferencesEditor.CreateEditor();
                preferencesEditor.SetBuildConfigurationName(value);
            }
        }

        private void InitializeConfigurationSettings() {
            List<string> configurationChoiceNames = GetVisibleConfigurations().Select(type => type.Name).OrderBy(name => name).ToList();
            EditorConfiguration.choices = configurationChoiceNames;
            EditorConfiguration.value = EditorConfigurationName;
            EditorConfiguration.RegisterValueChangedCallback(callback => {
                if (callback.newValue == callback.previousValue) {
                    return;
                }
                if (IsVisibleConfigurationName(callback.newValue)) {
                    EditorConfigurationName = callback.newValue;
                    ToolkitWindow.OnConfigurationChanged?.Invoke();
                }
            });
            BuildConfiguration.choices = configurationChoiceNames;
            BuildConfiguration.value = BuildConfigurationName;
            BuildConfiguration.RegisterValueChangedCallback(callback => {
                if (callback.newValue == callback.previousValue) {
                    return;
                }
                if (IsVisibleConfigurationName(callback.newValue)) {
                    BuildConfigurationName = callback.newValue;
                    ToolkitWindow.OnConfigurationChanged?.Invoke();
                }
            });
            ToolkitWindow.OnConfigurationChanged += () => {
                EditorConfiguration.value = EditorConfigurationName;
                BuildConfiguration.value = BuildConfigurationName;
            };
        }

        public void InitializeConfigurations() {
            var cardTemplate = VisualTreeReference.LoadVisualTree("PrimeToolkitCard");
            foreach (Type configurationType in GetVisibleConfigurations().OrderBy(type => type.Name)) {
                Configuration configurationInstance = ExternalMapping.CreateConfigurationInstance(configurationType.Name);
                if (configurationInstance == null) {
                    continue;
                }

                string hintText = string.Empty;
                if (configurationInstance.ReadOnly) {
                    hintText = "Read Only";
                }
                var horizontalCard = cardTemplate.CloneTree().Q<HorizontalCard>();
                horizontalCard.name = configurationType.Name;
                horizontalCard.HeaderText = configurationType.Name;
                horizontalCard.DescriptionText = configurationInstance.Description;
                horizontalCard.HintText = hintText;
                Texture2D configurationIconTexture = null;
                if (!string.IsNullOrEmpty(configurationInstance.IconName)) {
                    configurationIconTexture = PackageFiles.FindPlatformTextureAsset(configurationInstance.IconName);
                }
                if (configurationIconTexture.IsNullOrDestroyed()) {
                    horizontalCard.LetterText = configurationType.Name[..1].ToUpper();
                }
                else {
                    if (configurationInstance.IconName == "IconPrime") {
                        var logo = horizontalCard.Thumbnail.Q<Image>("CroppedIcon");
                        logo.image = configurationIconTexture;
                        logo.scaleMode = ScaleMode.ScaleToFit;
                        logo.uv = new Rect(96f / 512f, 8f / 512f, 361f / 512f, 372f / 512f);
                        logo.style.display = DisplayStyle.Flex;
                    } else {
                        horizontalCard.Thumbnail.style.backgroundImage = new StyleBackground(configurationIconTexture);
                    }
                    horizontalCard.LetterText = string.Empty;
                }
                horizontalCard.RegisterCallback<ClickEvent>(callback => {
                    DeselectCards();
                    horizontalCard.Select();
                    configurationInspector.SelectConfiguration(configurationType);
                    SelectedConfigurationName = configurationType.Name;
                });
                HorizontalCards.Add(horizontalCard);
                ContentContainer.Add(horizontalCard);
            }
            try {
                Type lastConfigurationType = GetVisibleConfigurations().First(type => type.Name == SelectedConfigurationName);
                configurationInspector.SelectConfiguration(lastConfigurationType);
                HorizontalCards.Where(x => x.name == SelectedConfigurationName).FirstOrDefault()?.Select();
            }
            catch {
                // Ignore failed attempt to select last configuration
            }
        }


        private static bool IsVisibleConfigurationName(string configurationName) {
            return GetVisibleConfigurations().Any(type => type.Name == configurationName);
        }
        private static IEnumerable<Type> GetVisibleConfigurations() {
            return ExternalMapping.Configurations.Values.Where(ShouldShowConfiguration);
        }
        private static bool ShouldShowConfiguration(Type configurationType) {
            return ToolkitExtensions.ShouldShowConfiguration(configurationType);
        }

        private void DeselectCards() {
            foreach (HorizontalCard card in HorizontalCards) {
                card.Deselect();
            }
        }

    }

}


