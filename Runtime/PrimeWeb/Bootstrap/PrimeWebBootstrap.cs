using AOT;
using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using Logger = PrimeGames.SDK.Common.Logger;
using PrimeGames.SDK.Viverse;

namespace PrimeGames.SDK.PrimeWeb {

    [Provider(typeof(IBootstrap))]
    public class PrimeWebBootstrap : CommonBootstrap {

        [DllImport(Naming.InternalDll)] private static extern void createPrimeSDK(string configurationJson, DelegateVoid onInstance);

        [MonoPInvokeCallback(typeof(DelegateVoid))]
        private static void OnCreateInstance(int senderId) {
            try {
                PrimeWebAudioSync.Initialize();
                OnInstanceCallbacks.PopInvokeAll();
            }
            catch (Exception exception) {
                Logger.CreateError(nameof(PrimeWebBootstrap), nameof(OnCreateInstance), exception);
            }
        }

        private static readonly Stack<Action> OnInstanceCallbacks = new();

        public PrimeWebBootstrap(PreferencesReader preferencesReader) {
            if (Application.isEditor) {
                Logger.CreateText(this, "Skip WebGL JavaScript bootstrap in Unity Editor.");
                SetInitialized();
                return;
            }

            OnInstanceCallbacks.Push(() => InitializePlatform(preferencesReader));
            YouTubePlayablesBridge.Initialize();
            PlatformSettings platformSettings = new(preferencesReader);
            platformSettings.msn.gameName = Application.productName;
            string platformSettingsJson = JsonUtility.ToJson(platformSettings);
            if (string.IsNullOrEmpty(platformSettingsJson)) {
                platformSettingsJson = Naming.EmptyJson;
            }
            Logger.CreateText(this, platformSettingsJson);
            createPrimeSDK(platformSettingsJson, OnCreateInstance);
        }

        private async void InitializePlatform(PreferencesReader preferences) {
            try {
                if (PrimeWebConfiguration.UseViverse) await ViverseRuntime.Initialize(preferences);
            }
            catch (Exception error) { Logger.CreateError(this, nameof(InitializePlatform), error); }
            finally { SetInitialized(); }
        }

    }

}
