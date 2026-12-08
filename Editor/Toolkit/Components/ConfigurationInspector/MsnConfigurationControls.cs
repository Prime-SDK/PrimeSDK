using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {
    internal static class MsnConfigurationControls {
        internal static void Create(VisualElement content, PropertyGroup settings, Action save) {
            var view = VisualTreeReference.LoadVisualTree("PrimeMsnSettings").CloneTree();
            var id = view.Q<TextField>("GameId");
            id.SetValueWithoutNotify((string)MsnPwaBuildProcessor.Field(settings, "gameId"));
            id.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "gameId", e.newValue.Trim()); save(); });
            var interval = view.Q<FloatField>("InterstitialInterval");
            interval.SetValueWithoutNotify((float)MsnPwaBuildProcessor.Field(settings, "interstitialInterval"));
            interval.RegisterValueChangedCallback(e => { float value = Mathf.Max(0, e.newValue); MsnPwaBuildProcessor.SetField(settings, "interstitialInterval", value); interval.SetValueWithoutNotify(value); save(); });
            var positions = new List<string> { "top", "bottom", "left", "right", "topleft", "topright", "bottomleft", "bottomright" };
            var bannerPosition = view.Q<DropdownField>("BannerPosition");
            var bannerSize = view.Q<DropdownField>("BannerSize");
            string position = ConfigurationInspector.SetDropdownChoices(bannerPosition, positions,
                (string)MsnPwaBuildProcessor.Field(settings, "bannerPosition"), "bottom");
            SetBannerSizes(bannerSize, position, settings);
            bannerPosition.RegisterValueChangedCallback(e => {
                MsnPwaBuildProcessor.SetField(settings, "bannerPosition", e.newValue);
                string selectedSize = SetBannerSizes(bannerSize, e.newValue, settings);
                MsnPwaBuildProcessor.SetField(settings, "bannerSize", selectedSize);
                save();
            });
            bannerSize.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "bannerSize", e.newValue); save(); });
            var warning = view.Q<Toggle>("PaymentWarning");
            warning.SetValueWithoutNotify((bool)MsnPwaBuildProcessor.Field(settings, "showPaymentWarning"));
            var languages = new List<string> { "Auto" };
            languages.AddRange(Enum.GetNames(typeof(LanguageType)));
            int language = (int)MsnPwaBuildProcessor.Field(settings, "paymentWarningLanguage");
            var warningLanguage = view.Q<DropdownField>("PaymentWarningLanguage");
            warningLanguage.choices = languages;
            warningLanguage.SetValueWithoutNotify(languages[Mathf.Clamp(language + 1, 0, languages.Count - 1)]);
            warningLanguage.SetEnabled(warning.value);
            warning.RegisterValueChangedCallback(e => {
                MsnPwaBuildProcessor.SetField(settings, "showPaymentWarning", e.newValue);
                warningLanguage.SetEnabled(e.newValue);
                save();
            });
            warningLanguage.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "paymentWarningLanguage", languages.IndexOf(e.newValue) - 1); save(); });
            var icon = view.Q<ObjectField>("GameIcon");
            icon.objectType = typeof(Texture2D);
            icon.allowSceneObjects = false;
            icon.SetValueWithoutNotify(AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath((string)MsnPwaBuildProcessor.Field(settings, "gameIconGuid"))));
            icon.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "gameIconGuid", AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.newValue))); save(); });
            view.Q<Button>("EditManifest").clicked += () => MsnManifestEditor.Open(settings, save);
            content.Add(view);
        }

        private static string SetBannerSizes(DropdownField field, string position, PropertyGroup settings) {
            var sizes = new List<string>(position switch {
                "top" => new[] { "320x50", "728x90", "970x250" },
                "left" or "right" => new[] { "320x50", "300x250", "300x600", "160x600" },
                "topleft" or "topright" or "bottomleft" or "bottomright" => new[] { "300x250" },
                _ => new[] { "320x50" }
            });
            return ConfigurationInspector.SetDropdownChoices(field, sizes, (string)MsnPwaBuildProcessor.Field(settings, "bannerSize"), sizes[0]);
        }
    }
    internal sealed class MsnManifestEditor : EditorWindow {
        private object settings;
        private Action save;
        private string json;
        internal static void Open(object settings, Action save) {
            var window = CreateInstance<MsnManifestEditor>(); window.settings = settings; window.save = save;
            window.json = (string)MsnPwaBuildProcessor.Field(settings, "manifestOverrides") ?? "{}";
            window.titleContent = new GUIContent("MSN PWA Manifest");
            window.ShowUtility();
        }
        private void OnEnable() {
            ToolkitWindow.LayoutPreferencesChanged += ApplyLayout;
            ApplyLayout();
        }
        private void OnDisable() => ToolkitWindow.LayoutPreferencesChanged -= ApplyLayout;
        private void ApplyLayout() {
            bool adaptive = ToolkitWindow.AdaptiveLayout;
            minSize = adaptive ? new Vector2(320, 260) : new Vector2(520, 400);
            rootVisualElement.EnableInClassList("prime-manifest-adaptive", adaptive);
        }
        private void CreateGUI() {
            VisualTreeReference.LoadVisualTree("PrimeMsnManifestEditor").CloneTree(rootVisualElement);
            var input = rootVisualElement.Q<TextField>("ManifestJson");
            input.SetValueWithoutNotify(json);
            input.RegisterValueChangedCallback(evt => json = evt.newValue);
            var error = rootVisualElement.Q<HelpBox>("ManifestError");
            error.style.display = DisplayStyle.None;
            void ShowError(Exception exception) {
                error.text = exception.Message;
                error.style.display = DisplayStyle.Flex;
            }
            rootVisualElement.Q<Button>("ImportManifest").clicked += () => {
                string path = EditorUtility.OpenFilePanel("Import PWA manifest", "", "webmanifest,json");
                if (string.IsNullOrEmpty(path)) return;
                try {
                    string imported = System.IO.File.ReadAllText(path);
                    MsnManifestJson.ParseObject(imported);
                    json = imported;
                    input.SetValueWithoutNotify(imported);
                    error.style.display = DisplayStyle.None;
                }
                catch (Exception exception) { ShowError(exception); }
            };
            rootVisualElement.Q<Button>("SaveManifest").clicked += () => {
                try {
                    MsnManifestJson.ParseObject(json);
                    MsnPwaBuildProcessor.SetField(settings, "manifestOverrides", json);
                    save();
                    Close();
                }
                catch (Exception exception) { ShowError(exception); }
            };
        }
    }
}
