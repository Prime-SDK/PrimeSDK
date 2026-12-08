using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PrimeGames.SDK.PrimeWeb {
    public enum MSNLeaderboardMode { Disabled, Numeric, Duration }
    public enum MSNLeaderboardSortOrder { Desc, Asc }

    [Serializable]
    public sealed class MsnPaymentWarningLocalization {
        public LanguageType Language;
        public string Message;
        public static string GetDefaultMessage(LanguageType language) => MsnPaymentWarning.GetMessage(language);
    }

    [Serializable]
    public class MSN_PropertyGroup : PropertyGroup {
        public override string Name => "MSN";
        [SerializeField] public string gameId = "";
        [SerializeField] public float interstitialInterval;
        [SerializeField] public string bannerPosition = "bottom";
        [SerializeField] public string bannerSize = "320x50";
        [SerializeField] public string gameIconGuid = "";
        [SerializeField] public MSNLeaderboardMode leaderboardMode = MSNLeaderboardMode.Numeric;
        [SerializeField] public MSNLeaderboardSortOrder leaderboardSortOrder = MSNLeaderboardSortOrder.Desc;
        [SerializeField] public int leaderboardDecimalPlaces;
        [SerializeField] public string manifestOverrides = "{}";
        [SerializeField] public string gameName = "";
        [SerializeField] public bool showPaymentWarning = true;
        [SerializeField] public int paymentWarningLanguage = -1;
        [SerializeField] private List<MsnPaymentWarningLocalization> paymentWarningLocalizations = CreatePaymentWarningLocalizations();
        public List<MsnPaymentWarningLocalization> PaymentWarningLocalizations => paymentWarningLocalizations ??= CreatePaymentWarningLocalizations();

        public string GetPaymentWarningMessage(LanguageType language) {
            foreach (var localization in PaymentWarningLocalizations)
                if (localization != null && localization.Language == language && !string.IsNullOrWhiteSpace(localization.Message))
                    return localization.Message;
            return MsnPaymentWarning.GetMessage(language);
        }

        private static List<MsnPaymentWarningLocalization> CreatePaymentWarningLocalizations() {
            var result = new List<MsnPaymentWarningLocalization>();
            foreach (LanguageType language in Enum.GetValues(typeof(LanguageType)))
                result.Add(new MsnPaymentWarningLocalization { Language = language, Message = MsnPaymentWarning.GetMessage(language) });
            return result;
        }
        public override StringProperty[] GetStringProperties() => new[] {
            new StringProperty("Game ID / Store ID", () => gameId, value => gameId = value)
        };
        public override FloatProperty[] GetFloatProperties() => new[] {
            new FloatProperty("Interstitial Interval (s)", () => interstitialInterval, value => interstitialInterval = Mathf.Max(0, value))
        };
    }
}
