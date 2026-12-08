using PrimeGames.SDK.Common;
using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace PrimeGames.SDK.PrimeWeb {

    [Serializable]
    public class CrazyGames_PropertyGroup : PropertyGroup {

        public override string Name => "CrazyGames";

        [SerializeField, Preserve] public bool enableBanners = false;
        [SerializeField, Preserve] public int bannerRefreshInterval = 30;
        [SerializeField, Preserve] public string bannerMode = "Static";
        [SerializeField, Preserve] public string bannerPosition = "bottom";
        [SerializeField, Preserve] public string bannerSize = "320x50";

        [SerializeField] public bool getUserToken = false;
        [SerializeField] public float interstitialInterval = 0;

        public override BoolProperty[] GetBoolProperties() {
            return new BoolProperty[] {
                new(
                    "Get User Token",
                    () => getUserToken,
                    (value) => { getUserToken = value; }
                )
            };
        }

        public override FloatProperty[] GetFloatProperties() {
            return new FloatProperty[] {
                new(
                    "Interstitial Interval (s)",
                    () => interstitialInterval,
                    (value) => { interstitialInterval = value; }
                )
            };
        }

    }

}
