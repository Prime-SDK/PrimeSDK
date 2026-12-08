using PrimeGames.SDK.Common;
using System;

namespace PrimeGames.SDK.SourceGenerator {

    public abstract class ExternalProviderReference : global::UnityEngine.ScriptableObject {

        public abstract Type InterfaceType { get; }
        public abstract Type ProviderType { get; }
        public virtual Type ProviderConfigurationType => null;

        public abstract object Create(IProviderContainer providerContainer);

        public virtual PropertyGroup CreateProviderConfiguration() {
            return null;
        }

    }

}
