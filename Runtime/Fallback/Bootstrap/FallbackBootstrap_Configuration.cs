using PrimeGames.SDK.Common;
using UnityEngine;

namespace PrimeGames.SDK.Fallback {

    [ProviderConfiguration(typeof(FallbackBootstrap))]
    public class FallbackBootstrap_Configuration : PropertyGroup {

        public override string Name => nameof(FallbackBootstrap);

        [field: SerializeField] public bool AutoWaitInitializationSDK { get; private set; } = false;

        public override BoolProperty[] GetBoolProperties() {
            return new BoolProperty[] {
                new(
                    nameof(AutoWaitInitializationSDK),
                    getter: () => AutoWaitInitializationSDK,
                    setter: (value) => { AutoWaitInitializationSDK = value; }
                )
            };
        }

    }

}

