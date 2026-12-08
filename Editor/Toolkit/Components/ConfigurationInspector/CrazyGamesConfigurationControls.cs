using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {
    internal static class CrazyGamesConfigurationControls {
        internal static void Create(VisualElement content, PropertyGroup settings, Action save, Action refresh) {
            var view = VisualTreeReference.LoadVisualTree("PrimeCrazyGamesSettings").CloneTree();
            content.Add(view);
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
            string mode = (string)MsnPwaBuildProcessor.Field(settings, "bannerMode");
            BindDropdown(bannerOptions.Q<DropdownField>("BannerMode"), modes, mode, value => {
                MsnPwaBuildProcessor.SetField(settings, "bannerMode", value);
                var allowed = Sizes(value);
                if (!allowed.Contains((string)MsnPwaBuildProcessor.Field(settings, "bannerSize")))
                    MsnPwaBuildProcessor.SetField(settings, "bannerSize", "320x50");
                save(); refresh();
            });
            BindDropdown(bannerOptions.Q<DropdownField>("BannerPosition"), new List<string> { "top", "bottom", "left", "right", "topleft", "topright", "bottomleft", "bottomright" },
                (string)MsnPwaBuildProcessor.Field(settings, "bannerPosition"), value => {
                    MsnPwaBuildProcessor.SetField(settings, "bannerPosition", value); save();
                }, "bottom");
            BindDropdown(bannerOptions.Q<DropdownField>("BannerSize"), Sizes(mode), (string)MsnPwaBuildProcessor.Field(settings, "bannerSize"), value => {
                MsnPwaBuildProcessor.SetField(settings, "bannerSize", value); save();
            });
            var refreshInterval = bannerOptions.Q<IntegerField>("RefreshInterval");
            refreshInterval.SetValueWithoutNotify(Math.Max(0, (int)MsnPwaBuildProcessor.Field(settings, "bannerRefreshInterval")));
            refreshInterval.RegisterValueChangedCallback(e => {
                int value = Math.Max(0, e.newValue);
                refreshInterval.SetValueWithoutNotify(value);
                MsnPwaBuildProcessor.SetField(settings, "bannerRefreshInterval", value);
                save();
            });
        }

        private static List<string> Sizes(string mode) => mode == "Responsive"
            ? new List<string> { "320x50", "728x90", "300x250", "468x60", "970x90", "160x600", "336x280", "300x600", "970x250", "250x250", "120x600" }
            : new List<string> { "320x50", "728x90", "300x250", "468x60", "320x100" };

        private static void BindDropdown(DropdownField field, List<string> options, string value, Action<string> changed, string fallback = null) {
            int index = options.IndexOf(value);
            if (index < 0) index = Math.Max(0, options.IndexOf(fallback));
            field.choices = options;
            field.index = index;
            field.RegisterValueChangedCallback(e => changed(e.newValue));
        }
    }
}
