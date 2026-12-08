using System;
using PrimeGames.SDK.Common;
using UnityEngine;

namespace PrimeGames.SDK.PrimeWeb {
    [Serializable]
    public sealed class YouTubePlayables_PropertyGroup : PropertyGroup {
        public override string Name => "YouTube Playables";
        [SerializeField] public bool enableInterstitialAds = true;
        [SerializeField] public bool enableRewardedAds = true;
        [SerializeField] public float interstitialInterval;
        [SerializeField] public string scoreBoardId = "";
    }
}
