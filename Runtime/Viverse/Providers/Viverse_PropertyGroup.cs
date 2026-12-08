using System;
using PrimeGames.SDK.Common;
using UnityEngine;

namespace PrimeGames.SDK.Viverse {
    public enum ViverseAdFormat { Video, Overlay }

    [Serializable]
    public sealed class Viverse_PropertyGroup : PropertyGroup {
        public override string Name => "Viverse";
        [SerializeField] public string appId = "";
        [SerializeField] public string adsSdkUrl = "https://www.viverse.com/static-assets/viverse-ad-sdk/0.0.6/viverse-ad-sdk.umd.js";
        [SerializeField] public ViverseAdFormat interstitialFormat;
        [SerializeField] public ViverseAdFormat rewardedFormat;
        [SerializeField] public float interstitialInterval = 30;
        public override StringProperty[] GetStringProperties() => new[] {
            new StringProperty("App ID", () => appId, value => appId = value.Trim()),
            new StringProperty("Ads SDK URL", () => adsSdkUrl, value => adsSdkUrl = value.Trim())
        };
        public override FloatProperty[] GetFloatProperties() => new[] {
            new FloatProperty("Interstitial Interval (s)", () => interstitialInterval, value => interstitialInterval = Mathf.Max(30, value))
        };
        public override EnumProperty[] GetEnumProperties() => new[] {
            new EnumProperty("Interstitial Format", () => interstitialFormat, value => interstitialFormat = (ViverseAdFormat)value),
            new EnumProperty("Rewarded Format", () => rewardedFormat, value => rewardedFormat = (ViverseAdFormat)value)
        };
    }
}
