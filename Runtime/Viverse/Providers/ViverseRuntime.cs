using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using PrimeGames.SDK.Common;

namespace PrimeGames.SDK.Viverse {
    public static class ViverseRuntime {
        private static bool? active;
        [DllImport(Naming.InternalDll)] private static extern bool primeSDK_isViverse(string settingsJson);

        public static bool IsActive(Func<string> settingsJson) {
#if UNITY_WEBGL && !UNITY_EDITOR
            return active ??= primeSDK_isViverse(settingsJson());
#else
            return false;
#endif
        }

        public static async Task Initialize(PreferencesReader preferences) {
            var context = ViverseContext.Get(preferences);
            await Task.WhenAll(context.AuthReady, context.AdsReady);
        }
    }
}
