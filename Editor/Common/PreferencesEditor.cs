using PrimeGames.SDK.Common;
using PrimeGames.SDK.SourceGenerator;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Editor {

    public class PreferencesEditor : PreferencesReader {

        private static Dictionary<string, DictionaryGroup> cachedDefaultValueGroups;

        public static bool CheckFileIntegrity() {
            bool hasChanges = false;
            PreferencesEditor preferencesEditor = CreateEditor();
            string editorConfigurationName = preferencesEditor.GetEditorConfigurationName();
            if (string.IsNullOrEmpty(editorConfigurationName)) {
                preferencesEditor.SetEditorConfigurationName("EditorConfiguration");
                hasChanges = true;
            }
            string buildConfigurationName = preferencesEditor.GetBuildConfigurationName();
            if (string.IsNullOrEmpty(buildConfigurationName)) {
                preferencesEditor.SetBuildConfigurationName("FallbackConfiguration");
                hasChanges = true;
            }
            return hasChanges;
        }

        public static PreferencesEditor CreateEditor() {
            Preferences preferences = LoadPreferencesFile();
            PreferencesEditor preferencesEditor = new(preferences);
            foreach (KeyValuePair<string, DictionaryGroup> defaultValueGroup in GetCachedDefaultValueGroups()) {
                preferencesEditor.InjectDefaultValueGroup(defaultValueGroup.Key, CloneDictionaryGroup(defaultValueGroup.Value));
            }
            return preferencesEditor;
        }

        private static Dictionary<string, DictionaryGroup> GetCachedDefaultValueGroups() {
            if (cachedDefaultValueGroups != null) {
                return cachedDefaultValueGroups;
            }

            cachedDefaultValueGroups = new Dictionary<string, DictionaryGroup>();
            foreach (string configurationName in ExternalMapping.Configurations.Keys) {
                Configuration configuration = ExternalMapping.CreateConfigurationInstance(configurationName);
                if (configuration == null) {
                    continue;
                }
                cachedDefaultValueGroups[configurationName] = ExternalMapping.CreateDefaultValuesGroup(configuration);
            }
            return cachedDefaultValueGroups;
        }

        private static DictionaryGroup CloneDictionaryGroup(DictionaryGroup source) {
            DictionaryGroup clone = new();
            foreach (KeyValuePair<string, bool> pair in source.boolCollection) {
                clone.boolCollection[pair.Key] = pair.Value;
            }
            foreach (KeyValuePair<string, int> pair in source.intCollection) {
                clone.intCollection[pair.Key] = pair.Value;
            }
            foreach (KeyValuePair<string, float> pair in source.floatCollection) {
                clone.floatCollection[pair.Key] = pair.Value;
            }
            foreach (KeyValuePair<string, string> pair in source.stringCollection) {
                clone.stringCollection[pair.Key] = pair.Value;
            }
            return clone;
        }

        private static Preferences LoadPreferencesFile() {
            string filePath = Path.Combine(Application.dataPath, Naming.Resources, Naming.PrimeSDK, nameof(Preferences)).NormalizePath();
            filePath = Path.ChangeExtension(filePath, "json");
            if (!File.Exists(filePath)) {
                Logger.CreateWarning(nameof(PreferencesEditor), "Creating new preferences file", filePath);
                return new Preferences();
            }
            string json = File.ReadAllText(filePath);
            return ParseFromJson(json);
        }

        public PreferencesEditor(Preferences preferences) : base(preferences) { }

        public void SetBuildConfigurationName(string configurationName) {
            SetString(Naming.Build, nameof(Configuration), configurationName);
        }

        public void SetEditorConfigurationName(string configurationName) {
            SetString(Naming.Editor, nameof(Configuration), configurationName);
        }

        public void SetBool(string groupKey, string key, bool value) {
            if (string.IsNullOrEmpty(groupKey) || string.IsNullOrEmpty(key)) {
                Logger.CreateError(this, "Invalid group or field key");
                return;
            }
            if (!preferenceGroups.ContainsKey(groupKey)) {
                preferenceGroups[groupKey] = new();
            }
            preferenceGroups[groupKey].boolCollection[key] = value;
            WriteToJson();
        }

        public void SetInt(string groupKey, string key, int value) {
            if (string.IsNullOrEmpty(groupKey) || string.IsNullOrEmpty(key)) {
                Logger.CreateError(this, "Invalid group or field key");
                return;
            }
            if (!preferenceGroups.ContainsKey(groupKey)) {
                preferenceGroups[groupKey] = new();
            }
            preferenceGroups[groupKey].intCollection[key] = value;
            WriteToJson();
        }

        public void SetFloat(string groupKey, string key, float value) {
            if (string.IsNullOrEmpty(groupKey) || string.IsNullOrEmpty(key)) {
                Logger.CreateError(this, "Invalid group or field key");
                return;
            }
            if (!preferenceGroups.ContainsKey(groupKey)) {
                preferenceGroups[groupKey] = new();
            }
            preferenceGroups[groupKey].floatCollection[key] = value;
            WriteToJson();
        }

        public void SetString(string groupKey, string key, string value) {
            if (string.IsNullOrEmpty(groupKey) || string.IsNullOrEmpty(key)) {
                Logger.CreateError(this, "Invalid group or field key");
                return;
            }
            if (!preferenceGroups.ContainsKey(groupKey)) {
                preferenceGroups[groupKey] = new();
            }
            preferenceGroups[groupKey].stringCollection[key] = value;
            WriteToJson();
        }

        private void WriteToJson() {
            try {
                Preferences preferences = CreatePreferences();
                string json = JsonUtility.ToJson(preferences, true);
                string assetsPath = Application.dataPath;
                string resourcesPath = Path.Combine(assetsPath, Naming.Resources).NormalizePath();
                Directory.CreateDirectory(resourcesPath);
                string fileName = $"{nameof(Preferences)}.json";
                string primeSDKPath = Path.Combine(resourcesPath, Naming.PrimeSDK).NormalizePath();
                Directory.CreateDirectory(primeSDKPath);
                string filePath = Path.Combine(primeSDKPath, fileName).NormalizePath();
                File.WriteAllText(filePath, json);
                AssetDatabase.Refresh();
            }
            catch (Exception exception) {
                Logger.CreateError(this, "Failed to write file", exception);
            }
        }

        private Preferences CreatePreferences() {
            Preferences preferences = new();
            foreach (string groupKey in preferenceGroups.Keys) {
                SerializableGroup serializableGroup = new();
                DictionaryGroup dictionaryGroup = preferenceGroups[groupKey];
                Dictionary<string, bool> boolCollection = dictionaryGroup.boolCollection;
                foreach (string boolKey in boolCollection.Keys) {
                    KeyBoolPair keyBoolPair = new() {
                        key = boolKey,
                        value = boolCollection[boolKey]
                    };
                    serializableGroup.boolCollection.Add(keyBoolPair);
                }
                Dictionary<string, int> intCollection = dictionaryGroup.intCollection;
                foreach (string intKey in intCollection.Keys) {
                    KeyIntPair keyIntPair = new() {
                        key = intKey,
                        value = intCollection[intKey]
                    };
                    serializableGroup.intCollection.Add(keyIntPair);
                }
                Dictionary<string, float> floatCollection = dictionaryGroup.floatCollection;
                foreach (string floatKey in floatCollection.Keys) {
                    KeyFloatPair keyFloatPair = new() {
                        key = floatKey,
                        value = floatCollection[floatKey]
                    };
                    serializableGroup.floatCollection.Add(keyFloatPair);
                }
                Dictionary<string, string> stringCollection = dictionaryGroup.stringCollection;
                foreach (string stringKey in stringCollection.Keys) {
                    KeyStringPair keyStringPair = new() {
                        key = stringKey,
                        value = stringCollection[stringKey]
                    };
                    serializableGroup.stringCollection.Add(keyStringPair);
                }
                KeySerializableGroupPair keySerializableGroupPair = new() {
                    key = groupKey,
                    group = serializableGroup
                };
                preferences.groupCollection.Add(keySerializableGroupPair);
            }
            return preferences;
        }

    }

}



