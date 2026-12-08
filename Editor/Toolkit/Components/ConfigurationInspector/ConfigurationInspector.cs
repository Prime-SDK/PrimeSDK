using PrimeGames.SDK.Common;
using PrimeGames.SDK.SourceGenerator;
using System.Collections;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Editor {

    internal partial class ConfigurationInspector : VisualElement {

        private const string LegacyVersionToggleName = "Enabled";
        private const string CountdownLocalizationsVisibleKey = "CountdownLocalizationsVisible";
        private const string AutoWaitInitializationSDKPropertyName = "AutoWaitInitializationSDK";
        private static readonly Dictionary<string, string> PlatformIconAliases = new() {
            { "Xiaomi", "XiaomiGames" },
            { "YouTube Playables", "YouTube" }
        };

        private readonly Dictionary<SettingsFoldout, Type> foldoutTypeMapping = new();
        private readonly Dictionary<SettingsFoldout, PropertyGroup> configurationMapping = new();

        private PreferencesEditor preferencesEditor;

        public ConfigurationInspector() {
            VisualTreeAsset asset = VisualTreeReference.LoadVisualTree(nameof(ConfigurationInspector));
            asset.CloneTree(this);
        }

        internal VisualElement ConfigurationView => this.Q<VisualElement>(nameof(ConfigurationView));
        internal VisualElement ConfigurationContainer => this.Q<VisualElement>(nameof(ConfigurationContainer));
        internal VisualElement ProvidersContainer => this.Q<VisualElement>(nameof(ProvidersContainer));
        internal VisualElement ProvidersView => this.Q<VisualElement>(nameof(ProvidersView));

        private string SelectedConfigurationName {
            get => PackageTools.GetPrefsString(nameof(SelectedConfigurationName), "EditorConfiguration");
            set => PackageTools.SetPrefsString(nameof(SelectedConfigurationName), value);
        }

        public void SelectConfiguration(Type configurationType) {
            string configurationName = configurationType.Name;
            Configuration configurationInstance = ExternalMapping.CreateConfigurationInstance(configurationName);
            SelectedConfigurationName = configurationName;
            preferencesEditor = PreferencesEditor.CreateEditor();
            Reset();
            InitializeConfigurationFoldouts(configurationInstance);
            InitializeProviderFoldouts(configurationInstance);
        }

        private void UpdateConfigurationFoldoutContent(SettingsFoldout settingsFoldout) {
            settingsFoldout.Clear();
            if (configurationMapping.TryGetValue(settingsFoldout, out PropertyGroup propertyGroup)) {
                Type propertyGroupType = propertyGroup.GetType();
                string preferencesKey = propertyGroupType.Name;

                string propertyGroupJson = preferencesEditor.GetPreferenceGroup(SelectedConfigurationName).GetString(preferencesKey, Naming.EmptyJson);
                bool isOverrideEnabled = preferencesEditor.IsOverrideModuleEnabled(SelectedConfigurationName, preferencesKey);

                PropertyGroup preferencesPropertyGroup = JsonUtility.FromJson(propertyGroupJson, propertyGroupType) as PropertyGroup;
                PropertyGroup defaultPropertyGroup = Activator.CreateInstance(propertyGroupType) as PropertyGroup; // TODO: create factory for this and avoid Activator
                PropertyGroup targetPropertyGroup = isOverrideEnabled ? preferencesPropertyGroup : defaultPropertyGroup;

                CreatePropertyFields(settingsFoldout, targetPropertyGroup, preferencesKey, true);
            }
        }

        private void InitializeConfigurationFoldouts(Configuration configurationInstance) {
            Type[] propertyGroupTypes = configurationInstance.PropertyGroups;
            if (propertyGroupTypes.Length > 0) {
                ConfigurationView.style.display = DisplayStyle.Flex;
            }
            else {
                ConfigurationView.style.display = DisplayStyle.None;
            }
            foreach (Type propertyGroupType in propertyGroupTypes) {
                ConfigurationContainer.Add(CreateConfigurationFoldout(propertyGroupType, configurationInstance.ReadOnly));
            }
        }

        private SettingsFoldout CreateConfigurationFoldout(Type propertyGroupType, bool readOnly, bool muted = false) {
            string preferencesKey = propertyGroupType.Name;

            PropertyGroup propertyGroup = Activator.CreateInstance(propertyGroupType) as PropertyGroup; // TODO: create factory for this and avoid Activator
            bool isOverrideEnabled = preferencesEditor.IsOverrideModuleEnabled(SelectedConfigurationName, preferencesKey);

            var groupFoldout = CloneControl<SettingsFoldout>("PrimeSettingsFoldout");
            groupFoldout.OverrideValue = isOverrideEnabled;
            groupFoldout.ContentVisible = preferencesEditor.GetPreferencesBool(SelectedConfigurationName, preferencesKey, Naming.Visible);
            groupFoldout.name = propertyGroup.Name;
            groupFoldout.Text = propertyGroup.Name;
            SetConfigurationFoldoutIcon(groupFoldout, propertyGroup, muted);
            groupFoldout.OnContentVisibleChange += () => {
                preferencesEditor.SetModuleBool(SelectedConfigurationName, preferencesKey, Naming.Visible, groupFoldout.ContentVisible);
            };
            groupFoldout.OnOverrideValueChange += () => {
                preferencesEditor.SetModuleBool(SelectedConfigurationName, preferencesKey, Naming.Override, groupFoldout.OverrideValue);
                UpdateConfigurationFoldoutContent(groupFoldout);
            };
            if (readOnly) {
                groupFoldout.HideOverrideToggle();
            }
            if (muted) {
                groupFoldout.SetMuted();
            }
            configurationMapping[groupFoldout] = propertyGroup;
            UpdateConfigurationFoldoutContent(groupFoldout);
            return groupFoldout;
        }

        private void SetConfigurationFoldoutIcon(SettingsFoldout foldout, PropertyGroup propertyGroup, bool muted) {
            string iconName = propertyGroup.Name;
            if (PlatformIconAliases.TryGetValue(iconName, out string alias)) {
                iconName = alias;
            }
            Texture2D platformIcon = PackageFiles.FindPlatformTextureAsset(iconName);
            foldout.SetIcon(platformIcon, muted);
        }

        private void WritePropertyGroup(string preferencesKey, PropertyGroup propertyGroup) {
            string json = JsonUtility.ToJson(propertyGroup);
            preferencesEditor.SetString(SelectedConfigurationName, preferencesKey, json);
        }

        private static T CloneControl<T>(string templateName) where T : VisualElement =>
            VisualTreeReference.LoadVisualTree(templateName).CloneTree().Q<T>();

        internal static string SetDropdownChoices(DropdownField field, List<string> choices, string value, string fallback) {
            string selected = choices.Contains(value) ? value : fallback;
            field.choices = choices;
            field.SetValueWithoutNotify(selected);
            return selected;
        }

        private void CreatePropertyFields(VisualElement contentContainer, PropertyGroup propertyGroup, string preferencesKey, bool clearContent) {
            if (clearContent) {
                contentContainer.Clear();
            }
            if (propertyGroup.GetType().Name == "MSN_PropertyGroup") {
                MsnConfigurationControls.Create(contentContainer, propertyGroup,
                    () => WritePropertyGroup(preferencesKey, propertyGroup));
                CreateCountdownLocalizationSection(contentContainer, propertyGroup, preferencesKey);
                return;
            }
            if (propertyGroup.GetType().Name == "CrazyGames_PropertyGroup") {
                CrazyGamesConfigurationControls.Create(contentContainer, propertyGroup,
                    () => WritePropertyGroup(preferencesKey, propertyGroup));
            }
            foreach (EnumProperty property in propertyGroup.GetEnumProperties()) {
                var enumField = CloneControl<EnumField>("PrimeInspectorEnumField");
                enumField.label = property.Name;
                enumField.Init(property.Getter());
                enumField.RegisterValueChangedCallback(callback => {
                    property.Setter.Invoke(callback.newValue);
                    WritePropertyGroup(preferencesKey, propertyGroup);
                });
                contentContainer.Add(enumField);
            }
            foreach (BoolProperty property in propertyGroup.GetBoolProperties()) {
                var boolField = CloneControl<BoolField>("PrimeInspectorBoolField");
                boolField.Name = property.Name;
                boolField.Value = property.Getter();
                boolField.OnToggleClick += () => {
                    bool value = property.Getter();
                    bool newValue = !value;
                    if (property.Name == AutoWaitInitializationSDKPropertyName && newValue && !ConfirmAutoWaitInitializationSDK()) {
                        boolField.Value = value;
                        return;
                    }

                    property.Setter(newValue);
                    boolField.Value = newValue;
                    WritePropertyGroup(preferencesKey, propertyGroup);
                    if (property.Name == AutoWaitInitializationSDKPropertyName) {
                        PrimeSDKWaitingSceneBuildPreprocessor.SyncWaitingScene(newValue);
                    }
                };
                contentContainer.Add(boolField);
            }
            foreach (StringProperty property in propertyGroup.GetStringProperties()) {
                var textField = CloneControl<TextField>("PrimeInspectorTextField");
                textField.label = property.Name;
                textField.SetValueWithoutNotify(property.Getter());
                textField.RegisterValueChangedCallback(callback => {
                    property.Setter(callback.newValue);
                    WritePropertyGroup(preferencesKey, propertyGroup);
                });
                contentContainer.Add(textField);
            }
            foreach (IntProperty property in propertyGroup.GetIntProperties()) {
                var integerField = CloneControl<IntegerField>("PrimeInspectorIntegerField");
                integerField.label = property.Name;
                integerField.SetValueWithoutNotify(property.Getter());
                integerField.RegisterValueChangedCallback(callback => {
                    property.Setter(callback.newValue);
                    WritePropertyGroup(preferencesKey, propertyGroup);
                });
                contentContainer.Add(integerField);
            }
            foreach (FloatProperty property in propertyGroup.GetFloatProperties()) {
                var floatField = CloneControl<FloatField>("PrimeInspectorFloatField");
                floatField.label = property.Name;
                floatField.SetValueWithoutNotify(property.Getter());
                floatField.RegisterValueChangedCallback(callback => {
                    property.Setter(callback.newValue);
                    WritePropertyGroup(preferencesKey, propertyGroup);
                });
                contentContainer.Add(floatField);
            }
            CreateCountdownLocalizationSection(contentContainer, propertyGroup, preferencesKey);
            CreateLegacyVersionSection(contentContainer, propertyGroup, preferencesKey);
        }

        private void CreateCountdownLocalizationSection(VisualElement contentContainer, PropertyGroup propertyGroup, string preferencesKey) {
            bool paymentWarning = propertyGroup.GetType().Name == "MSN_PropertyGroup";
            if (!paymentWarning && propertyGroup.GetType().Name != "PrimeWebAds_Configuration" && propertyGroup.GetType().Name != "PrototypeAds_Configuration") {
                return;
            }

            PropertyInfo localizationsProperty = propertyGroup.GetType().GetProperty(paymentWarning ? "PaymentWarningLocalizations" : "CountdownLocalizations", BindingFlags.Instance | BindingFlags.Public);
            if (localizationsProperty?.GetValue(propertyGroup) is not IList localizations) {
                return;
            }

            string visibleKey = paymentWarning ? "PaymentWarningLocalizationsVisible" : CountdownLocalizationsVisibleKey;
            bool isVisible = PackageTools.GetPrefsBool(visibleKey, false);
            var section = VisualTreeReference.LoadVisualTree("PrimeLocalizations").CloneTree();
            section.Q("Header").EnableInClassList("payment-warning-header", paymentWarning);
            section.Q<Label>("Title").text = paymentWarning ? $"Payment Warning ({localizations.Count})" : $"Countdown Localizations ({localizations.Count})";
            var toggleButton = section.Q<Button>("Toggle");
            toggleButton.text = isVisible ? "Hide" : "Show";
            toggleButton.clicked += () => {
                PackageTools.SetPrefsBool(visibleKey, !isVisible);
                CreatePropertyFields(contentContainer, propertyGroup, preferencesKey, true);
            };

            section.Q<Button>("Add").clicked += () => {
                AddCountdownLocalization(localizations);
                PackageTools.SetPrefsBool(visibleKey, true);
                WritePropertyGroup(preferencesKey, propertyGroup);
                CreatePropertyFields(contentContainer, propertyGroup, preferencesKey, true);
            };

            section.Q<Button>("Reset").clicked += () => {
                ResetCountdownLocalizations(localizations);
                PackageTools.SetPrefsBool(visibleKey, true);
                WritePropertyGroup(preferencesKey, propertyGroup);
                CreatePropertyFields(contentContainer, propertyGroup, preferencesKey, true);
            };

            var listContainer = section.Q("Rows");
            listContainer.style.display = isVisible ? DisplayStyle.Flex : DisplayStyle.None;
            var rowTemplate = VisualTreeReference.LoadVisualTree("PrimeLocalizationRow");

            for (int index = 0; index < localizations.Count; index++) {
                object localization = localizations[index];
                if (localization == null) {
                    continue;
                }
                listContainer.Add(CreateCountdownLocalizationRow(rowTemplate, localizations, index, localization, contentContainer, propertyGroup, preferencesKey));
            }

            contentContainer.Add(section);
        }

        private VisualElement CreateCountdownLocalizationRow(VisualTreeAsset rowTemplate, IList localizations, int index, object localization, VisualElement contentContainer, PropertyGroup propertyGroup, string preferencesKey) {
            Type localizationType = localization.GetType();
            FieldInfo languageField = localizationType.GetField("Language", BindingFlags.Instance | BindingFlags.Public);
            FieldInfo messageField = localizationType.GetField("Message", BindingFlags.Instance | BindingFlags.Public);

            var row = rowTemplate.CloneTree();

            Enum language = languageField?.GetValue(localization) as Enum ?? LanguageType.English;
            var languageFieldElement = row.Q<EnumField>("Language");
            languageFieldElement.Init(language);
            languageFieldElement.RegisterValueChangedCallback(evt => {
                languageField?.SetValue(localization, evt.newValue);
                WritePropertyGroup(preferencesKey, propertyGroup);
            });
            var messageFieldElement = row.Q<TextField>("Message");
            messageFieldElement.SetValueWithoutNotify(messageField?.GetValue(localization) as string ?? string.Empty);
            messageFieldElement.multiline = propertyGroup.GetType().Name == "MSN_PropertyGroup";
            row.Q("Row").EnableInClassList("countdown-localizations-row--multiline", messageFieldElement.multiline);
            messageFieldElement.RegisterValueChangedCallback(evt => {
                messageField?.SetValue(localization, evt.newValue);
                WritePropertyGroup(preferencesKey, propertyGroup);
            });
            row.Q<Button>("Remove").clicked += () => {
                localizations.RemoveAt(index);
                WritePropertyGroup(preferencesKey, propertyGroup);
                CreatePropertyFields(contentContainer, propertyGroup, preferencesKey, true);
            };

            return row;
        }

        private bool ConfirmAutoWaitInitializationSDK() {
            return PrimeEditorDialog.Confirm(
                "PrimeSDK Auto Wait Initialization",
                "Attention! We will add the PrimeSDK waiting scene with build index 0. Make sure your current first scene does not load a scene with index 1.\n\nВнимание! Мы добавим вам сцену с индексом 0, убедитесь что ваша текущая первая сцена не грузит сцену с индексом 1.",
                "Enable",
                "Cancel"
            );
        }

        private void AddCountdownLocalization(IList localizations) {
            Type localizationType = localizations.GetType().IsGenericType ? localizations.GetType().GetGenericArguments()[0] : null;
            if (localizationType == null) {
                return;
            }

            LanguageType language = GetFirstMissingCountdownLanguage(localizations);
            localizations.Add(CreateCountdownLocalization(localizationType, language));
        }

        private void ResetCountdownLocalizations(IList localizations) {
            Type localizationType = localizations.GetType().IsGenericType ? localizations.GetType().GetGenericArguments()[0] : null;
            if (localizationType == null) {
                return;
            }

            localizations.Clear();
            foreach (LanguageType language in Enum.GetValues(typeof(LanguageType))) {
                localizations.Add(CreateCountdownLocalization(localizationType, language));
            }
        }

        private static object CreateCountdownLocalization(Type localizationType, LanguageType language) {
            object localization = Activator.CreateInstance(localizationType);
            FieldInfo languageField = localizationType.GetField("Language", BindingFlags.Instance | BindingFlags.Public);
            FieldInfo messageField = localizationType.GetField("Message", BindingFlags.Instance | BindingFlags.Public);
            languageField?.SetValue(localization, language);
            var defaults = localizationType.GetMethod("GetDefaultMessage", BindingFlags.Static | BindingFlags.Public);
            messageField?.SetValue(localization, defaults?.Invoke(null, new object[] { language }) as string ?? GetDefaultCountdownMessageSafe(language));
            return localization;
        }

        private static LanguageType GetFirstMissingCountdownLanguage(IList localizations) {
            HashSet<LanguageType> usedLanguages = new();
            foreach (object localization in localizations) {
                FieldInfo languageField = localization?.GetType().GetField("Language", BindingFlags.Instance | BindingFlags.Public);
                if (languageField?.GetValue(localization) is LanguageType language) {
                    usedLanguages.Add(language);
                }
            }

            foreach (LanguageType language in Enum.GetValues(typeof(LanguageType))) {
                if (!usedLanguages.Contains(language)) {
                    return language;
                }
            }
            return LanguageType.English;
        }

        private static string GetDefaultCountdownMessageSafe(LanguageType language) {
            return language switch {
                LanguageType.Russian => "\u0420\u0435\u043a\u043b\u0430\u043c\u0430 \u043d\u0430\u0447\u043d\u0451\u0442\u0441\u044f \u0447\u0435\u0440\u0435\u0437",
                LanguageType.Japanese => "\u5e83\u544a\u958b\u59cb\u307e\u3067",
                LanguageType.Chinese => "\u5e7f\u544a\u5c06\u5728",
                LanguageType.Turkish => "Reklam \u015fu s\u00fcre i\u00e7inde ba\u015flayacak",
                LanguageType.Hindi => "\u0935\u093f\u091c\u094d\u091e\u093e\u092a\u0928 \u0936\u0941\u0930\u0942 \u0939\u094b\u0917\u093e",
                LanguageType.Korean => "\uad11\uace0 \uc2dc\uc791\uae4c\uc9c0",
                LanguageType.Portuguese => "O an\u00fancio come\u00e7a em",
                LanguageType.Indonesian => "Iklan dimulai dalam",
                LanguageType.German => "Werbung startet in",
                LanguageType.Spanish => "El anuncio empieza en",
                LanguageType.Italian => "L'annuncio inizia tra",
                LanguageType.Ukrainian => "\u0420\u0435\u043a\u043b\u0430\u043c\u0430 \u043f\u043e\u0447\u043d\u0435\u0442\u044c\u0441\u044f \u0447\u0435\u0440\u0435\u0437",
                LanguageType.Polish => "Reklama zacznie si\u0119 za",
                LanguageType.French => "La publicit\u00e9 commence dans",
                LanguageType.Danish => "Annoncen starter om",
                LanguageType.Czech => "Reklama za\u010dne za",
                LanguageType.Afrikaans => "Advertensie begin oor",
                LanguageType.Icelandic => "Augl\u00fdsing byrjar eftir",
                LanguageType.Norwegian => "Annonse starter om",
                LanguageType.Swedish => "Annonsen startar om",
                LanguageType.Dutch => "Advertentie start over",
                LanguageType.Slovak => "Reklama za\u010dne o",
                LanguageType.Thai => "\u0e42\u0e06\u0e29\u0e13\u0e32\u0e08\u0e30\u0e40\u0e23\u0e34\u0e48\u0e21\u0e43\u0e19",
                LanguageType.Vietnamese => "Qu\u1ea3ng c\u00e1o b\u1eaft \u0111\u1ea7u sau",
                _ => "Ad starts in"
            };
        }

        private void CreateLegacyVersionSection(VisualElement contentContainer, PropertyGroup propertyGroup, string preferencesKey) {
            BoolProperty legacyVersionProperty = GetLegacyVersionProperty(propertyGroup);
            if (legacyVersionProperty == null) {
                return;
            }

            var section = VisualTreeReference.LoadVisualTree("PrimeLegacyVersion").CloneTree();
            var legacyVersionField = section.Q<BoolField>("LegacyVersion");
            legacyVersionField.Name = legacyVersionProperty.Name;
            legacyVersionField.Value = legacyVersionProperty.Getter();
            legacyVersionField.OnToggleClick += () => {
                bool value = legacyVersionProperty.Getter();
                legacyVersionProperty.Setter(!value);
                legacyVersionField.Value = !value;
                WritePropertyGroup(preferencesKey, propertyGroup);
                CreatePropertyFields(contentContainer, propertyGroup, preferencesKey, true);
            };
            contentContainer.Add(section);
        }

        private BoolProperty GetLegacyVersionProperty(PropertyGroup propertyGroup) {
            Type propertyGroupType = propertyGroup.GetType();
            if (propertyGroupType.Name == "Y8New_PropertyGroup") {
                FieldInfo useNewSdkField = propertyGroupType.GetField("useNewSdk");
                if (useNewSdkField == null) {
                    return null;
                }
                return new BoolProperty(
                    LegacyVersionToggleName,
                    () => !(bool)useNewSdkField.GetValue(propertyGroup),
                    value => { useNewSdkField.SetValue(propertyGroup, !value); }
                );
            }
            if (propertyGroupType.Name == "LaggedNew_PropertyGroup") {
                FieldInfo useLegacySdkField = propertyGroupType.GetField("useLegacySdk");
                if (useLegacySdkField == null) {
                    return null;
                }
                return new BoolProperty(
                    LegacyVersionToggleName,
                    () => (bool)useLegacySdkField.GetValue(propertyGroup),
                    value => { useLegacySdkField.SetValue(propertyGroup, value); }
                );
            }
            return null;
        }

        private void InitializeProviderFoldouts(Configuration configurationInstance) {
            Dictionary<Type, Type[]> rootCollection = Mapping.RootModules;
            Type[] sortedRootInterfaces = rootCollection.Keys.ToArray();
            Array.Sort(sortedRootInterfaces, (a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
            foreach (Type rootInterface in sortedRootInterfaces) {
                string rootInterfaceName = rootInterface.Name;
                var rootFoldout = CloneControl<SettingsFoldout>("PrimeSettingsFoldout");
                rootFoldout.OverrideValue = preferencesEditor.IsOverrideModuleEnabled(SelectedConfigurationName, rootInterfaceName);
                rootFoldout.ContentVisible = preferencesEditor.GetPreferencesBool(SelectedConfigurationName, rootInterfaceName, Naming.Visible);
                rootFoldout.name = rootInterfaceName.TrimInterfacePrefix();
                rootFoldout.Text = rootInterfaceName.TrimInterfacePrefix();
                rootFoldout.OnContentVisibleChange += () => {
                    preferencesEditor.SetModuleBool(SelectedConfigurationName, rootInterfaceName, Naming.Visible, rootFoldout.ContentVisible);
                };
                rootFoldout.OnOverrideValueChange += () => {
                    preferencesEditor.SetModuleBool(SelectedConfigurationName, rootInterfaceName, Naming.Override, rootFoldout.OverrideValue);
                    UpdateProviderFoldoutContent(rootFoldout);
                };
                if (configurationInstance.ReadOnly) {
                    rootFoldout.HideOverrideToggle();
                }
                foldoutTypeMapping[rootFoldout] = rootInterface;
                UpdateProviderFoldoutContent(rootFoldout);
                ProvidersContainer.Add(rootFoldout);
            }
        }

        private void Reset() {
            foldoutTypeMapping.Clear();
            configurationMapping.Clear();
            ConfigurationContainer.Clear();
            ProvidersContainer.Clear();
        }

        private void UpdateProviderFoldoutContent(SettingsFoldout settingsFoldout) {
            settingsFoldout.Clear();
            Type rootInterface = foldoutTypeMapping[settingsFoldout];
            Type[] rootModules = Mapping.RootModules[rootInterface];
            if (rootModules.Length == 0) {
                Type providerEnumType = Mapping.ProviderEnums[rootInterface];
                CreateProviderDropdownField(settingsFoldout, rootInterface, rootInterface, providerEnumType);
            }
            else {
                foreach (Type interfaceModule in rootModules) {
                    Type providerEnumType = Mapping.ProviderEnums[interfaceModule];
                    CreateProviderDropdownField(settingsFoldout, rootInterface, interfaceModule, providerEnumType);
                }
            }
        }

        private void CreateProviderDropdownField(SettingsFoldout settingsFoldout, Type rootInterface, Type providerInterface, Type providerEnumType) {
            string preferencesProviderName = preferencesEditor.GetModuleString(SelectedConfigurationName, rootInterface.Name, providerEnumType.Name);
            string defaultProviderName = preferencesEditor.GetDefaultString(SelectedConfigurationName, rootInterface.Name, providerEnumType.Name);
            Enum defaultProviderEnum = defaultProviderName.ToEnumOrDefault(providerEnumType);
            Enum providerTypeEnum = preferencesProviderName.ToEnumOrDefault(providerEnumType, defaultProviderEnum);
            bool returnDefault = !preferencesEditor.IsOverrideModuleEnabled(SelectedConfigurationName, rootInterface.Name);
            string providerTypeName = providerTypeEnum?.ToString() ?? preferencesProviderName ?? defaultProviderName;
            Type providerType = ExternalMapping.GetProviderType(providerTypeName, providerInterface);

            CreateProviderDropdown(
                name: providerEnumType.Name,
                providerEnumType: providerEnumType,
                initialValue: providerTypeName,
                providerInterface: providerInterface,
                parent: settingsFoldout,
                onValueChanged: newValue => {
                    preferencesEditor.SetModuleString(SelectedConfigurationName, rootInterface.Name, providerEnumType.Name, newValue);
                    UpdateProviderFoldoutContent(settingsFoldout);
                }
            );

            if (providerType == null) {
                return;
            }
            if (MainFactory.GetProviderConfiguration(preferencesEditor, SelectedConfigurationName, providerType, returnDefault) is PropertyGroup providerConfiguration) {
                var settingsGroup = CloneControl<SettingsGroup>("PrimeSettingsGroup");
                string preferencesKey = providerConfiguration.GetType().Name;
                CreatePropertyFields(settingsGroup, providerConfiguration, preferencesKey, false);
                if (settingsGroup.contentContainer.childCount > 0) {
                    settingsFoldout.Add(settingsGroup);
                }
            }
        }

        private void CreateProviderDropdown(string name, Type providerEnumType, string initialValue, Type providerInterface, VisualElement parent, Action<string> onValueChanged) {
            List<string> choices = Enum.GetNames(providerEnumType).ToList();
            foreach (string providerName in ExternalMapping.GetProviderNames(providerInterface)) {
                if (choices.Contains(providerName) == false) {
                    choices.Add(providerName);
                }
            }
            if (string.IsNullOrEmpty(initialValue) == false && choices.Contains(initialValue) == false) {
                choices.Add(initialValue);
            }
            choices.Sort(StringComparer.Ordinal);

            var dropdownField = CloneControl<DropdownField>("PrimeProviderDropdown");
            dropdownField.label = name.InsertSpacing();
            dropdownField.choices = choices;
            dropdownField.SetValueWithoutNotify(initialValue);
            dropdownField.RegisterValueChangedCallback(callback => {
                if (callback.newValue != callback.previousValue) {
                    onValueChanged(callback.newValue);
                }
            });
            parent.Add(dropdownField);
        }

    }

}
