using PrimeGames.SDK.Common;
using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {
    internal static class MsnConfigurationControls {
        internal static void Create(VisualElement content, PropertyGroup settings, Action save, Action refresh) {
            var view = VisualTreeReference.LoadVisualTree("PrimeMsnSettings").CloneTree();
            content.Add(view);
            var id = view.Q<TextField>("GameId");
            id.SetValueWithoutNotify((string)MsnPwaBuildProcessor.Field(settings, "gameId"));
            id.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "gameId", e.newValue.Trim()); save(); });
            var interval = view.Q<FloatField>("InterstitialInterval");
            interval.SetValueWithoutNotify((float)MsnPwaBuildProcessor.Field(settings, "interstitialInterval"));
            interval.RegisterValueChangedCallback(e => { float value = Mathf.Max(0, e.newValue); MsnPwaBuildProcessor.SetField(settings, "interstitialInterval", value); interval.SetValueWithoutNotify(value); save(); });
            var positions = new System.Collections.Generic.List<string> { "top", "bottom", "left", "right", "topleft", "topright", "bottomleft", "bottomright" };
            string position = (string)MsnPwaBuildProcessor.Field(settings, "bannerPosition");
            if (!positions.Contains(position)) position = "bottom";
            var bannerPosition = view.Q<DropdownField>("BannerPosition");
            bannerPosition.choices = positions;
            bannerPosition.index = positions.IndexOf(position);
            bannerPosition.RegisterValueChangedCallback(e => {
                MsnPwaBuildProcessor.SetField(settings, "bannerPosition", e.newValue);
                var allowed = BannerSizes(e.newValue);
                if (!allowed.Contains((string)MsnPwaBuildProcessor.Field(settings, "bannerSize")))
                    MsnPwaBuildProcessor.SetField(settings, "bannerSize", allowed[0]);
                save(); refresh();
            });
            var sizes = BannerSizes(position);
            string size = (string)MsnPwaBuildProcessor.Field(settings, "bannerSize");
            var bannerSize = view.Q<DropdownField>("BannerSize");
            bannerSize.choices = sizes;
            bannerSize.index = Math.Max(0, sizes.IndexOf(size));
            bannerSize.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "bannerSize", e.newValue); save(); });
            var warning = view.Q<Toggle>("PaymentWarning");
            warning.SetValueWithoutNotify((bool)MsnPwaBuildProcessor.Field(settings, "showPaymentWarning"));
            warning.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "showPaymentWarning", e.newValue); save(); refresh(); });
            var languages = new System.Collections.Generic.List<string> { "Auto" };
            languages.AddRange(Enum.GetNames(typeof(LanguageType)));
            int language = (int)MsnPwaBuildProcessor.Field(settings, "paymentWarningLanguage");
            var warningLanguage = view.Q<DropdownField>("PaymentWarningLanguage");
            warningLanguage.choices = languages;
            warningLanguage.index = Mathf.Clamp(language + 1, 0, languages.Count - 1);
            warningLanguage.SetEnabled(warning.value);
            warningLanguage.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "paymentWarningLanguage", languages.IndexOf(e.newValue) - 1); save(); });
            var icon = view.Q<ObjectField>("GameIcon");
            icon.objectType = typeof(Texture2D);
            icon.allowSceneObjects = false;
            icon.SetValueWithoutNotify(AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath((string)MsnPwaBuildProcessor.Field(settings, "gameIconGuid"))));
            icon.RegisterValueChangedCallback(e => { MsnPwaBuildProcessor.SetField(settings, "gameIconGuid", AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.newValue))); save(); });
            view.Q<Button>("EditManifest").clicked += () => MsnManifestEditor.Open(settings, save);
        }
        private static System.Collections.Generic.List<string> BannerSizes(string position) => new(position switch {
            "top" => new[] { "320x50", "728x90", "970x250" },
            "left" or "right" => new[] { "320x50", "300x250", "300x600", "160x600" },
            "topleft" or "topright" or "bottomleft" or "bottomright" => new[] { "300x250" },
            _ => new[] { "320x50" }
        });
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
