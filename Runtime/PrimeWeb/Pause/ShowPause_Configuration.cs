using PrimeGames.SDK.Common;
using UnityEngine;

namespace PrimeGames.SDK.PrimeWeb {

    [ProviderConfiguration(typeof(ShowPause))]
    public class ShowPause_Configuration : PropertyGroup {

        public override string Name => nameof(ShowPause);

        [field: SerializeField] public bool HideContinuePromptBranding { get; private set; } = false;
        [field: SerializeField] public bool HideAdsContinuePromptBranding { get; private set; } = false;

        public override BoolProperty[] GetBoolProperties() {
            return new BoolProperty[] {
                new(
                    "Hide Continue Prompt Branding",
                    getter: () => HideContinuePromptBranding,
                    setter: value => { HideContinuePromptBranding = value; }
                ),
                new(
                    "Hide Ads Continue Prompt Branding",
                    getter: () => HideAdsContinuePromptBranding,
                    setter: value => { HideAdsContinuePromptBranding = value; }
                )
            };
        }

    }

}
