using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace PrimeGames.SDK.Editor {

    internal static class ToolkitExtensions {

        private static List<IToolkitExtension> extensions;
        private static List<IToolkitBuildSettingsExtension> buildSettingsExtensions;

        public static IReadOnlyList<IToolkitExtension> All {
            get {
                extensions ??= FindExtensions<IToolkitExtension>().ToList();
                return extensions;
            }
        }

        public static IReadOnlyList<IToolkitBuildSettingsExtension> BuildSettingsExtensions {
            get {
                buildSettingsExtensions ??= FindExtensions<IToolkitBuildSettingsExtension>().ToList();
                return buildSettingsExtensions;
            }
        }

        public static IEnumerable<IToolkitExtension> AvailableNavigationExtensions => All.Where(extension => extension.IsNavigationAvailable());

        public static IEnumerable<IToolkitBuildSettingsExtension> AvailableBuildSettingsExtensions => BuildSettingsExtensions.Where(extension => extension.IsBuildSettingsAvailable());

        public static bool ShouldShowConfiguration(Type configurationType) {
            List<IToolkitExtension> configurationExtensions = All
                .Where(extension => extension.HandlesConfiguration(configurationType))
                .ToList();
            if (configurationExtensions.Count == 0) {
                return true;
            }

            return configurationExtensions.Any(extension => extension.ShouldShowConfiguration(configurationType));
        }

        public static IToolkitExtension GetNavigationExtension(string navigationItemName) {
            return AvailableNavigationExtensions.FirstOrDefault(extension => extension.NavigationItemName == navigationItemName);
        }

        private static IEnumerable<T> FindExtensions<T>() where T : class {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                Type[] types;
                try {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception) {
                    types = exception.Types.Where(type => type != null).ToArray();
                }
                catch {
                    continue;
                }

                foreach (Type type in types) {
                    if (type == null || type.IsAbstract || typeof(T).IsAssignableFrom(type) == false) {
                        continue;
                    }

                    if (Activator.CreateInstance(type, true) is T extension) {
                        yield return extension;
                    }
                }
            }
        }

    }

}
