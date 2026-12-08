using PrimeGames.SDK.Common;
using PrimeGames.SDK.SourceGenerator;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace PrimeGames.SDK {

    internal partial class MainFactory {

        public string ConfigurationName { get; private set; }

        public PreferencesReader CreatePreferencesReader() {
            if (providerContainer.Contains<PreferencesReader>()) {
                return providerContainer.First<PreferencesReader>();
            }
            PreferencesReader preferencesReader = PreferencesReader.CreateReader();
            ConfigurationName = preferencesReader.GetConfigurationName();
            Configuration configurationInstance = ExternalMapping.CreateConfigurationInstance(ConfigurationName);
            if (configurationInstance == null) {
                Logger.CreateWarning(nameof(PrimeSDK), nameof(Configuration), ConfigurationName, "not found");
                ConfigurationName = "FallbackConfiguration";
                configurationInstance = ExternalMapping.CreateConfigurationInstance(ConfigurationName);
            }

            if (configurationInstance == null) {
                Logger.CreateError(nameof(PrimeSDK), nameof(Configuration), ConfigurationName, "fallback was not found");
                configurationInstance = new EditorConfiguration();
            }

            DictionaryGroup defaultValueGroup = ExternalMapping.CreateDefaultValuesGroup(configurationInstance);
            preferencesReader.InjectDefaultValueGroup(ConfigurationName, defaultValueGroup);
            foreach (Type providerType in GetProviderConfigurationProviderTypes()) {
                Type providerConfigurationType = ExternalMapping.GetProviderConfigurationType(providerType);
                if (providerConfigurationType == null) {
                    continue;
                }

                Type interfaceType = ExternalMapping.GetProviderInterface(providerType);
                Type rootType = ExternalMapping.GetRootInterface(interfaceType);
                string rootName = rootType?.Name ?? interfaceType?.Name ?? string.Empty;
                bool isOverrideModuleEnabled = preferencesReader.IsOverrideModuleEnabled(ConfigurationName, rootName);
                object providerConfigurationInstance = GetProviderConfiguration(preferencesReader, ConfigurationName, providerType, !isOverrideModuleEnabled);
                if (providerConfigurationInstance != null) {
                    providerContainer.Register(providerConfigurationType, providerConfigurationInstance);
                }
            }
            providerContainer.Register<PreferencesReader>(preferencesReader);
            return preferencesReader;
        }

        public static object GetProviderConfiguration(PreferencesReader preferencesReader, string configurationName, Type providerType, bool returnDefault) {
            Logger.CreateText(nameof(PreferencesReader), "Reading", providerType.Name, "as default", returnDefault);
            if (returnDefault) {
                return ExternalMapping.CreateProviderConfigurationInstance(providerType.Name);
            }
            Type propertyGroupType = ExternalMapping.GetProviderConfigurationType(providerType);
            PropertyGroup propertyGroup = propertyGroupType == null ? null : preferencesReader.GetPreferencesPropertyGroup(configurationName, propertyGroupType);
            if (propertyGroup != null) {
                Logger.CreateText(nameof(PreferencesReader), "Applying custom", propertyGroup.Name, "values");
                return propertyGroup;
            }
            Logger.CreateWarning(nameof(PreferencesReader), "Fallback to default", providerType.Name, "values");
            return ExternalMapping.CreateProviderConfigurationInstance(providerType.Name);
        }

        private IEnumerable<Type> GetProviderConfigurationProviderTypes() {
            foreach (Type providerType in Mapping.ProviderConfigurations.Keys) {
                yield return providerType;
            }

            foreach (Type configurationType in ExternalMapping.GetExternalProviderConfigurationTypes()) {
                Type providerType = ExternalMapping.GetProviderConfigurationProviderType(configurationType);
                if (providerType != null) {
                    yield return providerType;
                }
            }
        }

        private TInterface CreateExternalProvider<TInterface>() where TInterface : class {
            Type interfaceType = typeof(TInterface);
#if UNITY_WEBGL
            if (ConfigurationName == nameof(PrimeGames.SDK.PrimeWeb.PrimeWebConfiguration)) {
                string rootName = ExternalMapping.GetRootInterface(interfaceType)?.Name ?? interfaceType.Name;
                string selected = preferencesReader.GetModuleString(ConfigurationName, rootName, interfaceType.Name.Substring(1) + "Provider");
                Type runtimeProvider = PrimeGames.SDK.PrimeWeb.PrimeWebConfiguration.GetViverseProvider(interfaceType, selected);
                bool legacyViverseProvider = runtimeProvider != null && selected.StartsWith("Viverse", StringComparison.Ordinal);
                if (runtimeProvider != null && (PrimeGames.SDK.PrimeWeb.PrimeWebConfiguration.UseViverse || legacyViverseProvider)) {
                    if (!PrimeGames.SDK.PrimeWeb.PrimeWebConfiguration.UseViverse) {
                        runtimeProvider = ExternalMapping.GetProviderType("PrimeWeb" + interfaceType.Name.Substring(1), interfaceType);
                    }
                    var instance = (TInterface)Activator.CreateInstance(runtimeProvider, CreateConstructorArguments(runtimeProvider));
                    providerContainer.Register(interfaceType, instance);
                    return instance;
                }
            }
#endif
            if (ExternalMapping.TryCreateProviderForConfiguration(ConfigurationName, providerContainer, out TInterface explicitProvider) == false) {
                return null;
            }

            if (explicitProvider == null) {
                return null;
            }

            providerContainer.Register(interfaceType, explicitProvider);
            Logger.CreateText(nameof(PrimeSDK), interfaceType.Name, "provided by explicit configuration factory", ConfigurationName);
            return explicitProvider;
        }
        private TInterface CreateExternalProvider<TInterface>(string providerName) where TInterface : class {
            Type interfaceType = typeof(TInterface);
            if (ExternalMapping.TryCreateProvider(providerName, providerContainer, out TInterface explicitProvider)) {
                if (explicitProvider == null) {
                    return null;
                }

                providerContainer.Register(interfaceType, explicitProvider);
                Logger.CreateText(nameof(PrimeSDK), interfaceType.Name, "provided by explicit factory", providerName);
                return explicitProvider;
            }

            Type providerType = ExternalMapping.GetProviderType(providerName, interfaceType);
            if (providerType == null) {
                return null;
            }

            object[] arguments = CreateConstructorArguments(providerType);
            object provider = Activator.CreateInstance(providerType, arguments);
            if (provider is not TInterface typedProvider) {
                Logger.CreateError(nameof(PrimeSDK), providerName, "is not", interfaceType.Name);
                return null;
            }

            providerContainer.Register(interfaceType, typedProvider);
            Logger.CreateText(nameof(PrimeSDK), interfaceType.Name, "provided by external", providerName);
            return typedProvider;
        }

        private object[] CreateConstructorArguments(Type providerType) {
            ConstructorInfo constructor = providerType.GetConstructors()
                .OrderByDescending(item => item.GetParameters().Length)
                .FirstOrDefault();
            if (constructor == null) {
                return Array.Empty<object>();
            }

            ParameterInfo[] parameters = constructor.GetParameters();
            object[] arguments = new object[parameters.Length];
            for (int i = 0; i < parameters.Length; i++) {
                Type parameterType = parameters[i].ParameterType;
                if (typeof(PropertyGroup).IsAssignableFrom(parameterType)) {
                    arguments[i] = ResolveProviderConfiguration(providerType, parameterType);
                    continue;
                }

                arguments[i] = ResolveProviderDependency(parameterType);
            }

            return arguments;
        }

        private object ResolveProviderConfiguration(Type providerType, Type configurationType) {
            MethodInfo firstMethod = typeof(IProviderContainer).GetMethod(nameof(IProviderContainer.First))?.MakeGenericMethod(configurationType);
            object existingConfiguration = firstMethod?.Invoke(providerContainer, new object[] { null });
            if (existingConfiguration != null) {
                return existingConfiguration;
            }

            object configuration = GetProviderConfiguration(preferencesReader, ConfigurationName, providerType, returnDefault: false)
                                   ?? Activator.CreateInstance(configurationType);
            providerContainer.Register(configurationType, configuration);
            return configuration;
        }

        private object ResolveProviderDependency(Type dependencyType) {
            MethodInfo firstMethod = typeof(IProviderContainer).GetMethod(nameof(IProviderContainer.First))?.MakeGenericMethod(dependencyType);
            object dependency = firstMethod?.Invoke(providerContainer, new object[] { null });
            if (dependency != null) {
                return dependency;
            }

            Logger.CreateWarning(nameof(PrimeSDK), "External provider dependency was not found", dependencyType.Name);
            return null;
        }

        public IEventAggregator CreateEventAggregator() {
            if (providerContainer.Contains<IEventAggregator>()) {
                return providerContainer.First<IEventAggregator>();
            }
            IEventAggregator eventAggregator = new EventAggregator();
            providerContainer.Register<IEventAggregator>(eventAggregator);
            return eventAggregator;
        }

        public IEventDispatcher CreateEventDispatcher() {
            if (providerContainer.Contains<IEventDispatcher>()) {
                return providerContainer.First<IEventDispatcher>();
            }
            IEventDispatcher eventDispatcher = new EventDispatcher(nameof(PrimeSDK));
            providerContainer.Register<IEventDispatcher>(eventDispatcher);
            return eventDispatcher;
        }

    }

}
