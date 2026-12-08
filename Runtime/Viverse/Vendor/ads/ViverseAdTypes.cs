using System;
using UnityEngine;

namespace ViverseAdSDK
{

    [Serializable]
    public class ViverseAdInitOptions
    {

        public string appId;
    }

    public static class ViverseAdEventName
    {
        public const string InitializeSuccess = "onInitializeSuccess";
        public const string InitializeError   = "onInitializeError";

        public const string BannerReady  = "onBannerReady";
        public const string BannerError  = "onBannerError";
        public const string BannerClosed = "onBannerClosed";

        public const string FullscreenReady         = "onFullscreenReady";
        public const string FullscreenBreakStart    = "onFullscreenBreakStart";
        public const string FullscreenBreakEnd      = "onFullscreenBreakEnd";
        public const string FullscreenRewardGranted = "onFullscreenRewardGranted";
        public const string FullscreenError         = "onFullscreenError";
    }

    [Serializable]
    internal class ViverseAdCallbackPayload
    {
        public string eventName;
        public string data;
    }

    public enum BannerAnchor
    {
        TopLeft     = 0,
        Top         = 1,
        TopRight    = 2,
        MiddleLeft  = 3,
        Middle      = 4,
        MiddleRight = 5,
        BottomLeft  = 6,
        Bottom      = 7,
        BottomRight = 8,
    }

    public enum BannerSize
    {
        Leaderboard_728x90,
        LargeRectangle_336x280,
        MediumRectangle_300x250,
        MobileBanner_300x50,
        WideSkyscraper_160x600,
    }

    public static class BannerSizeHelper
    {
        public static (int width, int height) GetDimensions(BannerSize size)
        {
            switch (size)
            {
                case BannerSize.Leaderboard_728x90:      return (728, 90);
                case BannerSize.LargeRectangle_336x280:  return (336, 280);
                case BannerSize.MediumRectangle_300x250: return (300, 250);
                case BannerSize.MobileBanner_300x50:     return (300, 50);
                case BannerSize.WideSkyscraper_160x600:  return (160, 600);
                default:
                    throw new ArgumentException(
                        $"Invalid BannerSize '{size}'. Allowed values: " +
                        "Leaderboard_728x90, LargeRectangle_336x280, MediumRectangle_300x250, " +
                        "MobileBanner_300x50, WideSkyscraper_160x600.",
                        nameof(size));
            }
        }
    }

    [Serializable]
    public class BannerOptions
    {

        public BannerSize Size = BannerSize.MediumRectangle_300x250;

        public BannerAnchor Anchor = BannerAnchor.Bottom;

        public int MarginPx = 0;

        public int ZIndex = 9999;
    }

    [Serializable]
    public class BannerHandle
    {
        public string BannerId;
    }

    [Serializable]
    internal class BannerCallbackData
    {
        public string bannerId;
        public string errorMessage;
    }

    public enum FullscreenAdFormat
    {
        Overlay,
        Video,
        RewardOverlay,
        RewardVideo,
    }

    public static class FullscreenAdFormatHelper
    {
        public static string ToSdkFormat(FullscreenAdFormat format)
        {
            switch (format)
            {
                case FullscreenAdFormat.Overlay:       return "overlay";
                case FullscreenAdFormat.Video:         return "video";
                case FullscreenAdFormat.RewardOverlay: return "reward_overlay";
                case FullscreenAdFormat.RewardVideo:   return "reward_video";
                default:
                    throw new ArgumentException($"Invalid FullscreenAdFormat '{format}'.", nameof(format));
            }
        }
    }

    [Serializable]
    public class FullscreenAdHandle
    {
        public string RequestId;
        public FullscreenAdFormat Format;
    }

    [Serializable]
    internal class FullscreenCallbackData
    {
        public string requestId;
        public string format;
        public string errorMessage;
        public bool skipped;
        public float rewardAmount;
        public string rewardType;
    }
}
