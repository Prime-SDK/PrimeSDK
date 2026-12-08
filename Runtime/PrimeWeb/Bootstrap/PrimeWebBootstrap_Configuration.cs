using PrimeGames.SDK.Common;
using UnityEngine;

namespace PrimeGames.SDK.PrimeWeb {

    [ProviderConfiguration(typeof(PrimeWebBootstrap))]
    public class PrimeWebBootstrap_Configuration : PropertyGroup {

        public override string Name => nameof(PrimeWebBootstrap);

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

