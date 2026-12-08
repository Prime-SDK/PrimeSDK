using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {
    internal static class CrazyGamesConfigurationControls {
        internal static void Create(VisualElement content, PropertyGroup settings, Action save) {
            var view = VisualTreeReference.LoadVisualTree("PrimeCrazyGamesSettings").CloneTree();
            var enabled = view.Q<BoolField>("EnableBanners");
            enabled.Name = "Enable Banners";
            enabled.Value = (bool)MsnPwaBuildProcessor.Field(settings, "enableBanners");
            var bannerOptions = view.Q("BannerOptions");
            bannerOptions.SetEnabled(enabled.Value);
            enabled.OnToggleClick += () => {
                bool value = !(bool)MsnPwaBuildProcessor.Field(settings, "enableBanners");
                MsnPwaBuildProcessor.SetField(settings, "enableBanners", value);
                enabled.Value = value;
                bannerOptions.SetEnabled(value);
                save();
            };

            var modes = new List<string> { "Static", "Responsive" };
            var modeField = bannerOptions.Q<DropdownField>("BannerMode");
            var sizeField = bannerOptions.Q<DropdownField>("BannerSize");
            string mode = ConfigurationInspector.SetDropdownChoices(modeField, modes,
                (string)MsnPwaBuildProcessor.Field(settings, "bannerMode"), "Static");
            SetBannerSizes(sizeField, mode, settings);
            modeField.RegisterValueChangedCallback(e => {
                MsnPwaBuildProcessor.SetField(settings, "bannerMode", e.newValue);
                string selectedSize = SetBannerSizes(sizeField, e.newValue, settings);
                MsnPwaBuildProcessor.SetField(settings, "bannerSize", selectedSize);
                save();
            });
            var positionField = bannerOptions.Q<DropdownField>("BannerPosition");
            var positions = new List<string> { "top", "bottom", "left", "right", "topleft", "topright", "bottomleft", "bottomright" };
            ConfigurationInspector.SetDropdownChoices(positionField, positions,
                (string)MsnPwaBuildProcessor.Field(settings, "bannerPosition"), "bottom");
            positionField.RegisterValueChangedCallback(e => {
                MsnPwaBuildProcessor.SetField(settings, "bannerPosition", e.newValue);
                save();
            });
            sizeField.RegisterValueChangedCallback(e => {
                MsnPwaBuildProcessor.SetField(settings, "bannerSize", e.newValue);
                save();
            });
            var refreshInterval = bannerOptions.Q<IntegerField>("RefreshInterval");
            refreshInterval.SetValueWithoutNotify(Math.Max(0, (int)MsnPwaBuildProcessor.Field(settings, "bannerRefreshInterval")));
            refreshInterval.RegisterValueChangedCallback(e => {
                int value = Math.Max(0, e.newValue);
                refreshInterval.SetValueWithoutNotify(value);
                MsnPwaBuildProcessor.SetField(settings, "bannerRefreshInterval", value);
                save();
            });
            content.Add(view);
        }

        private static string SetBannerSizes(DropdownField field, string mode, PropertyGroup settings) {
            var sizes = mode == "Responsive"
                ? new List<string> { "320x50", "728x90", "300x250", "468x60", "970x90", "160x600", "336x280", "300x600", "970x250", "250x250", "120x600" }
                : new List<string> { "320x50", "728x90", "300x250", "468x60", "320x100" };
            return ConfigurationInspector.SetDropdownChoices(field, sizes, (string)MsnPwaBuildProcessor.Field(settings, "bannerSize"), "320x50");
        }
    }
}
