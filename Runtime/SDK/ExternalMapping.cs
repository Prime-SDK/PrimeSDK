using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace PrimeGames.SDK.SourceGenerator {

    public static class ExternalMapping {

        private static Type[] allTypes;
        private static Dictionary<string, Type> externalConfigurations;
        private static Dictionary<string, Type> allConfigurations;
        private static Type[] externalProviderConfigurationTypes;
        private static readonly Dictionary<string, Type> registeredConfigurations = new();
        private static readonly Dictionary<string, Func<Configuration>> registeredConfigurationFactories = new();
        private static readonly Dictionary<string, Type> registeredProviderTypes = new();
        private static readonly Dictionary<string, ProviderFactoryRegistration> registeredProviderFactories = new();
        private static readonly Dictionary<string, Dictionary<string, string>> registeredProviderDefaultsByConfiguration = new();
        private static readonly Dictionary<string, Dictionary<Type, ProviderFactoryRegistration>> registeredProviderFactoriesByConfiguration = new();
        private static readonly Dictionary<string, Dictionary<Type, ExternalProviderReference>> registeredProviderReferencesByConfiguration = new();
        private static readonly List<Type> registeredProviderConfigurationTypes = new();
        private static readonly Dictionary<Type, Type> registeredProviderConfigurationByProviderType = new();
        private static readonly Dictionary<Type, Func<PropertyGroup>> registeredProviderConfigurationFactoriesByProviderType = new();
        private static Dictionary<string, Type> externalProviderTypes;
        private static Dictionary<Type, Type> externalProviderConfigurationByProviderType;
        private static bool externalRegistriesLoaded;

        private sealed class ProviderFactoryRegistration {
            public readonly Type providerType;
            public readonly Type interfaceType;
            public readonly Func<IProviderContainer, object> factory;

            public ProviderFactoryRegistration(Type providerType, Type interfaceType, Func<IProviderContainer, object> factory) {
                this.providerType = providerType;
                this.interfaceType = interfaceType;
                this.factory = factory;
            }
        }

        public static Dictionary<string, Type> Configurations {
            get {
                EnsureExternalRegistriesLoaded();
                if (allConfigurations != null) {
                    return allConfigurations;
                }

                allConfigurations = new Dictionary<string, Type>(Mapping.Configurations);
                foreach (KeyValuePair<string, Type> configuration in registeredConfigurations) {
                    allConfigurations[configuration.Key] = configuration.Value;
                }

                foreach (KeyValuePair<string, Type> configuration in ExternalConfigurations) {
                    allConfigurations[configuration.Key] = configuration.Value;
                }
                return allConfigurations;
            }
        }

        private static Dictionary<string, Type> ExternalConfigurations {
            get {
                if (externalConfigurations == null) {
                    externalConfigurations = FindExternalConfigurations();
                }
                return externalConfigurations;
            }
        }

        public static Configuration CreateConfigurationInstance(string name) {
            EnsureExternalRegistriesLoaded();
            Configuration configuration = Mapping.CreateConfigurationInstance(name);
            if (configuration != null) {
                LogResolve(nameof(Configuration), name, "generated mapping", configuration.GetType());
                return configuration;
            }

            if (registeredConfigurationFactories.TryGetValue(name, out Func<Configuration> registeredConfigurationFactory)) {
                Configuration registeredConfiguration = registeredConfigurationFactory?.Invoke();
                if (registeredConfiguration != null) {
                    LogResolve(nameof(Configuration), name, "explicit factory", registeredConfiguration.GetType());
                    return registeredConfiguration;
                }
            }

            if (registeredConfigurations.TryGetValue(name, out Type registeredConfigurationType)) {
                LogResolve(nameof(Configuration), name, "explicit registry", registeredConfigurationType);
                return Activator.CreateInstance(registeredConfigurationType) as Configuration;
            }

            if (ExternalConfigurations.TryGetValue(name, out Type configurationType)) {
                LogResolve(nameof(Configuration), name, "reflection cache", configurationType);
                return Activator.CreateInstance(configurationType) as Configuration;
            }

            Type freshConfigurationType = FindExternalConfiguration(name);
            if (freshConfigurationType != null) {
                externalConfigurations ??= new Dictionary<string, Type>();
                externalConfigurations[name] = freshConfigurationType;
                allConfigurations = null;
                LogResolve(nameof(Configuration), name, "fresh reflection", freshConfigurationType);
                return Activator.CreateInstance(freshConfigurationType) as Configuration;
            }

            Logger.CreateWarning("PrimeSDK", nameof(Configuration), name, "not resolved by external mapping");
            return null;
        }

        public static void RegisterConfiguration(Type type) {
            if (type == null || type.IsAbstract || typeof(Configuration).IsAssignableFrom(type) == false) {
                return;
            }

            registeredConfigurations[type.Name] = type;
            allConfigurations = null;
            LogRegistration(nameof(Configuration), type.Name, type);
        }

        public static void RegisterConfiguration<T>(Func<T> factory) where T : Configuration {
            if (factory == null) {
                return;
            }

            Type type = typeof(T);
            registeredConfigurations[type.Name] = type;
            registeredConfigurationFactories[type.Name] = () => factory();
            allConfigurations = null;
            LogRegistration("Configuration factory", type.Name, type);
        }

        public static void RegisterProvider(Type type) {
            if (type == null || type.IsAbstract || HasProviderAttribute(type) == false) {
                return;
            }

            registeredProviderTypes[type.Name] = type;
            LogRegistration("Provider", type.Name, type);
        }

        public static void RegisterProvider<TInterface, TProvider>(Func<IProviderContainer, TProvider> factory) where TProvider : class, TInterface {
            if (factory == null) {
                return;
            }

            Type providerType = typeof(TProvider);
            Type interfaceType = typeof(TInterface);
            registeredProviderTypes[providerType.Name] = providerType;
            registeredProviderFactories[providerType.Name] = new ProviderFactoryRegistration(providerType, interfaceType, container => factory(container));
            LogRegistration("Provider factory", providerType.Name, providerType);
        }

        public static void RegisterProviderReference<TConfiguration>(ExternalProviderReference providerReference) where TConfiguration : Configuration {
            if (providerReference == null || providerReference.InterfaceType == null || providerReference.ProviderType == null) {
                return;
            }

            Type configurationType = typeof(TConfiguration);
            registeredProviderTypes[providerReference.ProviderType.Name] = providerReference.ProviderType;
            if (registeredProviderReferencesByConfiguration.TryGetValue(configurationType.Name, out Dictionary<Type, ExternalProviderReference> providerReferences) == false) {
                providerReferences = new Dictionary<Type, ExternalProviderReference>();
                registeredProviderReferencesByConfiguration[configurationType.Name] = providerReferences;
            }

            providerReferences[providerReference.InterfaceType] = providerReference;
            if (providerReference.ProviderConfigurationType != null) {
                if (registeredProviderConfigurationTypes.Contains(providerReference.ProviderConfigurationType) == false) {
                    registeredProviderConfigurationTypes.Add(providerReference.ProviderConfigurationType);
                }

                registeredProviderConfigurationByProviderType[providerReference.ProviderType] = providerReference.ProviderConfigurationType;
                registeredProviderConfigurationFactoriesByProviderType[providerReference.ProviderType] = providerReference.CreateProviderConfiguration;
            }

            LogRegistration("Provider asset reference", $"{configurationType.Name}.{providerReference.InterfaceType.Name}", providerReference.ProviderType);
        }
        public static void RegisterProviderDefault<TConfiguration, TInterface, TProvider>() where TConfiguration : Configuration where TProvider : class, TInterface {
            Type configurationType = typeof(TConfiguration);
            Type interfaceType = typeof(TInterface);
            Type providerType = typeof(TProvider);
            string moduleName = interfaceType.Name.TrimInterfacePrefix();
            Type rootType = GetRootInterface(interfaceType) ?? interfaceType;
            string providerKey = Naming.Key(rootType.Name, $"{moduleName}Provider");
            RegisterProviderDefault(configurationType.Name, providerKey, providerType.Name);
            RegisterProviderDefault(configurationType.Name, interfaceType, providerType);
        }

        public static void RegisterProviderDefault(string configurationName, string providerKey, string providerName) {
            if (string.IsNullOrEmpty(configurationName) || string.IsNullOrEmpty(providerKey) || string.IsNullOrEmpty(providerName)) {
                return;
            }

            if (registeredProviderDefaultsByConfiguration.TryGetValue(configurationName, out Dictionary<string, string> providerDefaults) == false) {
                providerDefaults = new Dictionary<string, string>();
                registeredProviderDefaultsByConfiguration[configurationName] = providerDefaults;
            }

            providerDefaults[providerKey] = providerName;
            LogRegistration("Provider default", $"{configurationName}.{providerKey}", GetProviderType(providerName));
        }

        public static void RegisterProviderDefault(string configurationName, Type interfaceType, Type providerType) {
            if (string.IsNullOrEmpty(configurationName) || interfaceType == null || providerType == null) {
                return;
            }

            if (registeredProviderFactories.TryGetValue(providerType.Name, out ProviderFactoryRegistration registration) == false) {
                return;
            }

            if (registeredProviderFactoriesByConfiguration.TryGetValue(configurationName, out Dictionary<Type, ProviderFactoryRegistration> providerFactories) == false) {
                providerFactories = new Dictionary<Type, ProviderFactoryRegistration>();
                registeredProviderFactoriesByConfiguration[configurationName] = providerFactories;
            }

            providerFactories[interfaceType] = registration;
            LogRegistration("Provider direct default", $"{configurationName}.{interfaceType.Name}", providerType);
        }

        public static string GetProviderName(string configurationName, string interfaceName, string providerKeyName, string fallbackProviderName) {
            EnsureExternalRegistriesLoaded();
            string providerKey = Naming.Key(interfaceName, providerKeyName);
            if (registeredProviderDefaultsByConfiguration.TryGetValue(configurationName, out Dictionary<string, string> providerDefaults)
                && providerDefaults.TryGetValue(providerKey, out string providerName)) {
                return providerName;
            }

            return fallbackProviderName;
        }
        public static void RegisterProviderConfiguration(Type type) {
            if (type == null || type.IsAbstract || typeof(PropertyGroup).IsAssignableFrom(type) == false) {
                return;
            }

            Type providerType = GetProviderConfigurationProviderType(type);
            if (providerType == null) {
                return;
            }

            if (registeredProviderConfigurationTypes.Contains(type) == false) {
                registeredProviderConfigurationTypes.Add(type);
            }

            registeredProviderConfigurationByProviderType[providerType] = type;
            LogRegistration("Provider configuration", providerType.Name, type);
        }

        public static void RegisterConfiguration<T>() where T : Configuration {
            RegisterConfiguration(typeof(T));
        }

        public static void RegisterProvider<T>() {
            RegisterProvider(typeof(T));
        }

        public static void RegisterProviderConfiguration<TProvider, TConfiguration>(Func<TConfiguration> factory) where TConfiguration : PropertyGroup {
            if (factory == null) {
                return;
            }

            Type providerType = typeof(TProvider);
            Type configurationType = typeof(TConfiguration);
            if (registeredProviderConfigurationTypes.Contains(configurationType) == false) {
                registeredProviderConfigurationTypes.Add(configurationType);
            }

            registeredProviderConfigurationByProviderType[providerType] = configurationType;
            registeredProviderConfigurationFactoriesByProviderType[providerType] = () => factory();
            LogRegistration("Provider configuration factory", providerType.Name, configurationType);
        }

        public static void RegisterProviderConfiguration<T>() where T : PropertyGroup {
            RegisterProviderConfiguration(typeof(T));
        }

        public static DictionaryGroup CreateDefaultValuesGroup(Configuration configuration) {
            if (configuration == null) {
                return DictionaryGroup.Empty;
            }

            DictionaryGroup dictionaryGroup = configuration.CreateDefaultValuesGroup();
            InjectProviderDefaults(configuration, dictionaryGroup);
            return dictionaryGroup;
        }

        private static void InjectProviderDefaults(Configuration configuration, DictionaryGroup dictionaryGroup) {
            foreach (PropertyInfo property in configuration.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)) {
                if (property.PropertyType != typeof(string) || property.Name.EndsWith("ProviderName", StringComparison.Ordinal) == false) {
                    continue;
                }

                string moduleName = property.Name.Substring(0, property.Name.Length - "ProviderName".Length);
                if (TryGetProviderKey(moduleName, out string providerKey) == false) {
                    continue;
                }

                if (property.GetValue(configuration) is string providerName) {
                    dictionaryGroup.stringCollection[providerKey] = providerName;
                    RegisterProviderDefault(configuration.GetType().Name, providerKey, providerName);
                }
            }
        }

        private static bool TryGetProviderKey(string moduleName, out string providerKey) {
            foreach (KeyValuePair<Type, Type[]> rootModule in Mapping.RootModules) {
                string rootModuleName = rootModule.Key.Name.TrimInterfacePrefix();
                if (rootModule.Value.Length == 0 && rootModuleName == moduleName) {
                    providerKey = Naming.Key(rootModule.Key.Name, $"{moduleName}Provider");
                    return true;
                }

                foreach (Type interfaceModule in rootModule.Value) {
                    if (interfaceModule.Name.TrimInterfacePrefix() == moduleName) {
                        providerKey = Naming.Key(rootModule.Key.Name, $"{moduleName}Provider");
                        return true;
                    }
                }
            }

            providerKey = null;
            return false;
        }

        public static IEnumerable<Type> GetExternalProviderConfigurationTypes() {
            EnsureExternalRegistriesLoaded();
            if (externalProviderConfigurationTypes == null) {
                externalProviderConfigurationTypes = GetAllTypes()
                    .Where(type => type.IsAbstract == false)
                    .Where(type => typeof(PropertyGroup).IsAssignableFrom(type))
                    .Where(type => GetProviderConfigurationProviderType(type) != null)
                    .ToArray();
            }

            return registeredProviderConfigurationTypes.Concat(externalProviderConfigurationTypes);
        }

        public static Type GetProviderConfigurationType(Type providerType) {
            EnsureExternalRegistriesLoaded();
            if (Mapping.ProviderConfigurations.TryGetValue(providerType, out Type generatedConfigurationType)) {
                return generatedConfigurationType;
            }

            if (registeredProviderConfigurationByProviderType.TryGetValue(providerType, out Type registeredConfigurationType)) {
                return registeredConfigurationType;
            }

            return GetExternalProviderConfigurationMap().TryGetValue(providerType, out Type externalConfigurationType)
                ? externalConfigurationType
                : null;
        }

        public static PropertyGroup CreateProviderConfigurationInstance(string providerName) {
            PropertyGroup propertyGroup = Mapping.CreateProviderConfigurationInstance(providerName);
            if (propertyGroup != null) {
                return propertyGroup;
            }

            Type providerType = GetProviderType(providerName);
            if (providerType != null && registeredProviderConfigurationFactoriesByProviderType.TryGetValue(providerType, out Func<PropertyGroup> factory)) {
                return factory?.Invoke();
            }

            Type configurationType = providerType == null ? null : GetProviderConfigurationType(providerType);
            return configurationType == null ? null : Activator.CreateInstance(configurationType) as PropertyGroup;
        }

        public static bool TryCreateProviderForConfiguration<TInterface>(string configurationName, IProviderContainer providerContainer, out TInterface provider) where TInterface : class {
            EnsureExternalRegistriesLoaded();
            provider = null;
            if (string.IsNullOrEmpty(configurationName)) {
                return false;
            }

            Type interfaceType = typeof(TInterface);
            if (registeredProviderReferencesByConfiguration.TryGetValue(configurationName, out Dictionary<Type, ExternalProviderReference> providerReferences)
                && providerReferences.TryGetValue(interfaceType, out ExternalProviderReference providerReference)) {
                object providerInstance = providerReference.Create(providerContainer);
                if (providerInstance is not TInterface typedProvider) {
                    Logger.CreateError("PrimeSDK", providerReference.ProviderType.Name, "asset reference returned invalid provider");
                    return true;
                }

                provider = typedProvider;
                return true;
            }

            if (registeredProviderFactoriesByConfiguration.TryGetValue(configurationName, out Dictionary<Type, ProviderFactoryRegistration> providerFactories)
                && providerFactories.TryGetValue(interfaceType, out ProviderFactoryRegistration registration)) {
                return TryCreateProvider(registration, providerContainer, out provider);
            }

            return false;
        }

        public static bool TryCreateProvider<TInterface>(string providerName, IProviderContainer providerContainer, out TInterface provider) where TInterface : class {
            EnsureExternalRegistriesLoaded();
            provider = null;
            if (string.IsNullOrEmpty(providerName) || registeredProviderFactories.TryGetValue(providerName, out ProviderFactoryRegistration registration) == false) {
                return false;
            }

            return TryCreateProvider(registration, providerContainer, out provider);
        }

        private static bool TryCreateProvider<TInterface>(ProviderFactoryRegistration registration, IProviderContainer providerContainer, out TInterface provider) where TInterface : class {
            provider = null;
            Type requestedInterfaceType = typeof(TInterface);
            if (requestedInterfaceType.IsAssignableFrom(registration.providerType) == false && requestedInterfaceType.IsAssignableFrom(registration.interfaceType) == false) {
                Logger.CreateError("PrimeSDK", registration.providerType.Name, "is not", requestedInterfaceType.Name);
                return true;
            }

            object providerInstance = registration.factory?.Invoke(providerContainer);
            if (providerInstance is not TInterface typedProvider) {
                Logger.CreateError("PrimeSDK", registration.providerType.Name, "factory returned invalid provider");
                return true;
            }

            provider = typedProvider;
            return true;
        }

        public static Type GetProviderType(string providerName, Type interfaceType = null) {
            EnsureExternalRegistriesLoaded();
            if (string.IsNullOrEmpty(providerName)) {
                return null;
            }

            if (Mapping.ProviderTypes.TryGetValue(providerName, out Type generatedProviderType)) {
                return generatedProviderType;
            }

            if (registeredProviderFactories.TryGetValue(providerName, out ProviderFactoryRegistration registration)
                && (interfaceType == null || interfaceType.IsAssignableFrom(registration.providerType) || interfaceType.IsAssignableFrom(registration.interfaceType))) {
                return registration.providerType;
            }

            if (registeredProviderTypes.TryGetValue(providerName, out Type registeredProviderType)
                && (interfaceType == null || interfaceType.IsAssignableFrom(registeredProviderType))) {
                return registeredProviderType;
            }

            return GetExternalProviderTypes().TryGetValue(providerName, out Type externalProviderType)
                   && (interfaceType == null || interfaceType.IsAssignableFrom(externalProviderType))
                ? externalProviderType
                : null;
        }

        public static IEnumerable<string> GetProviderNames(Type interfaceType) {
            foreach (KeyValuePair<string, Type> provider in Mapping.ProviderTypes) {
                if (interfaceType == null || interfaceType.IsAssignableFrom(provider.Value)) {
                    yield return provider.Key;
                }
            }

            foreach (KeyValuePair<string, Type> provider in registeredProviderTypes) {
                if (interfaceType == null || interfaceType.IsAssignableFrom(provider.Value)) {
                    yield return provider.Key;
                }
            }

            foreach (KeyValuePair<string, Type> provider in GetExternalProviderTypes()) {
                if (interfaceType == null || interfaceType.IsAssignableFrom(provider.Value)) {
                    yield return provider.Key;
                }
            }
        }
        public static Type GetProviderInterface(Type providerType, Type fallbackInterfaceType = null) {
            if (providerType == null) {
                return fallbackInterfaceType;
            }

            if (Mapping.ProviderToInterface.TryGetValue(providerType, out Type generatedInterfaceType)) {
                return generatedInterfaceType;
            }

            Type providerInterface = providerType.GetInterfaces()
                .Where(type => type.GetCustomAttributes(typeof(ModuleAttribute), inherit: false).Length > 0)
                .OrderBy(type => type.Name)
                .FirstOrDefault();
            return providerInterface ?? fallbackInterfaceType;
        }

        public static Type GetRootInterface(Type interfaceType) {
            if (interfaceType == null) {
                return null;
            }

            if (Mapping.InterfaceToRoot.TryGetValue(interfaceType, out Type generatedRootType)) {
                return generatedRootType;
            }

            foreach (KeyValuePair<Type, Type[]> rootModule in Mapping.RootModules) {
                if (rootModule.Key == interfaceType || rootModule.Value.Contains(interfaceType)) {
                    return rootModule.Key;
                }
            }

            return interfaceType;
        }

        private static Dictionary<string, Type> FindExternalConfigurations() {
            Dictionary<string, Type> configurations = new();
            foreach (Type type in GetAllTypes()) {
                if (IsExternalConfiguration(type) == false) {
                    continue;
                }

                configurations[type.Name] = type;
            }
            return configurations;
        }

        private static Type FindExternalConfiguration(string name) {
            foreach (Type type in GetFreshAllTypes()) {
                if (type.Name != name || IsExternalConfiguration(type) == false) {
                    continue;
                }

                return type;
            }

            return null;
        }

        private static bool IsExternalConfiguration(Type type) {
            if (type == null || type.IsAbstract || typeof(Configuration).IsAssignableFrom(type) == false) {
                return false;
            }

            if (type.GetCustomAttributes(typeof(ConfigurationAttribute), inherit: false).Length == 0) {
                return false;
            }

            return Mapping.Configurations.ContainsKey(type.Name) == false;
        }

        public static Type GetProviderConfigurationProviderType(Type configurationType) {
            CustomAttributeData attributeData = configurationType.CustomAttributes
                .FirstOrDefault(attribute => attribute.AttributeType == typeof(ProviderConfigurationAttribute));
            if (attributeData == null || attributeData.ConstructorArguments.Count == 0) {
                return null;
            }

            return attributeData.ConstructorArguments[0].Value as Type;
        }


        private static Dictionary<string, Type> GetExternalProviderTypes() {
            if (externalProviderTypes != null) {
                return externalProviderTypes;
            }

            externalProviderTypes = GetAllTypes()
                .Where(type => type.IsAbstract == false)
                .Where(HasProviderAttribute)
                .GroupBy(type => type.Name)
                .ToDictionary(group => group.Key, group => group.First());
            return externalProviderTypes;
        }

        private static Dictionary<Type, Type> GetExternalProviderConfigurationMap() {
            if (externalProviderConfigurationByProviderType != null) {
                return externalProviderConfigurationByProviderType;
            }

            externalProviderConfigurationByProviderType = GetExternalProviderConfigurationTypes()
                .Select(configurationType => new {
                    ProviderType = GetProviderConfigurationProviderType(configurationType),
                    ConfigurationType = configurationType
                })
                .Where(pair => pair.ProviderType != null)
                .GroupBy(pair => pair.ProviderType)
                .ToDictionary(group => group.Key, group => group.First().ConfigurationType);
            return externalProviderConfigurationByProviderType;
        }
        private static bool HasProviderAttribute(Type type) {
            return type.GetCustomAttributes(typeof(ProviderAttribute), inherit: false).Length > 0;
        }

        private static void EnsureExternalRegistriesLoaded() {
            if (externalRegistriesLoaded) {
                return;
            }

            externalRegistriesLoaded = true;
            ExternalMappingRegistry[] registries = global::UnityEngine.Resources.LoadAll<ExternalMappingRegistry>("PrimeSDK/ExternalMappings");
            foreach (ExternalMappingRegistry registry in registries) {
                if (registry == null) {
                    continue;
                }

                Logger.CreateText("PrimeSDK", "External mapping registry loaded", registry.name, registry.GetType().FullName);
                registry.Register();
            }
        }

        private static IEnumerable<Type> GetAllTypes() {
            if (allTypes == null) {
                allTypes = GetFreshAllTypes().ToArray();
            }

            return allTypes;
        }

        private static IEnumerable<Type> GetFreshAllTypes() {
            return AppDomain.CurrentDomain.GetAssemblies().SelectMany(GetTypesSafely);
        }

        private static void LogRegistration(string category, string key, Type type) {
            Logger.CreateText("PrimeSDK", "Registered", category, key, type?.FullName ?? "<unavailable>");
        }

        private static void LogResolve(string category, string key, string source, Type type) {
            Logger.CreateText("PrimeSDK", category, key, "resolved from", source, type?.FullName ?? "<unavailable>");
        }

        private static IEnumerable<Type> GetTypesSafely(Assembly assembly) {
            try {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception) {
                return exception.Types.Where(type => type != null);
            }
            catch {
                return Array.Empty<Type>();
            }
        }

    }

}





