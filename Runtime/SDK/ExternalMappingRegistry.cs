using PrimeGames.SDK.Common;
using System;
using UnityEngine;

namespace PrimeGames.SDK.SourceGenerator {

    public abstract class ExternalMappingRegistry : ScriptableObject {

        [SerializeField] private ExternalProviderReference[] providerReferences = Array.Empty<ExternalProviderReference>();

        public abstract void Register();

        protected void RegisterProviderReferencesFor<TConfiguration>() where TConfiguration : Configuration {
            foreach (ExternalProviderReference providerReference in providerReferences) {
                if (providerReference == null) {
                    continue;
                }

                ExternalMapping.RegisterProviderReference<TConfiguration>(providerReference);
            }
        }

    }

}
