using PrimeGames.SDK.Common;
using System.Runtime.InteropServices;

namespace PrimeGames.SDK.PrimeWeb {
    internal static class PrimeWebAudioSync {
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_audio_notifyMuted(bool muted);
        private static bool initialized;

        public static void Initialize() {
            if (initialized) return;
            initialized = true;
            CommonAudio.UserAudioStateChanged += OnUserState;
            OnUserState(CommonAudio.UserVolume, CommonAudio.UserPause);
        }

        private static void OnUserState(float volume, bool pause) {
#if UNITY_WEBGL && !UNITY_EDITOR
            primeSDK_audio_notifyMuted(pause || volume <= 0f);
#endif
        }
    }
}
