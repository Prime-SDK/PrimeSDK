using System;
using System.Runtime.InteropServices;
using AOT;
using PrimeGames.SDK.Common;

namespace PrimeGames.SDK.PrimeWeb {
    public static class YouTubePlayablesBridge {
        [DllImport(Naming.InternalDll)] private static extern bool primeSDK_youtube_isActive();
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_youtube_attach(DelegateInt audio, DelegateInt pause);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_youtube_reloadData(int senderId, DelegateInt complete);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_youtube_openContent(string id, bool playable);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_youtube_health(bool warning);
        private static bool initialized;
        private static int nextRequest;
        private static readonly System.Collections.Generic.Dictionary<int, Action<bool>> reloadCallbacks = new();
        internal static bool IsPaused { get; private set; }
        internal static event Action<bool> PauseChanged;
        public static bool IsActive {
            get {
#if UNITY_WEBGL && !UNITY_EDITOR
                return primeSDK_youtube_isActive();
#else
                return false;
#endif
            }
        }
        internal static void Initialize() {
            if (initialized || !IsActive) return;
            initialized = true;
            UnityEngine.Application.logMessageReceived += OnLog;
#if UNITY_WEBGL && !UNITY_EDITOR
            primeSDK_youtube_attach(OnAudio, OnPause);
#endif
        }
        [MonoPInvokeCallback(typeof(DelegateInt))]
        private static void OnAudio(int sender, int muted) { CommonAudio.SetPlatformMuted(muted != 0); }
        [MonoPInvokeCallback(typeof(DelegateInt))]
        private static void OnPause(int sender, int paused) { IsPaused = paused != 0; PauseChanged?.Invoke(IsPaused); }
        private static void OnLog(string message, string stack, UnityEngine.LogType type) {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (type == UnityEngine.LogType.Warning) primeSDK_youtube_health(true);
            else if (type == UnityEngine.LogType.Error || type == UnityEngine.LogType.Exception || type == UnityEngine.LogType.Assert) primeSDK_youtube_health(false);
#endif
        }
        [MonoPInvokeCallback(typeof(DelegateInt))]
        private static void OnReload(int sender, int success) {
            if (!reloadCallbacks.TryGetValue(sender, out var callback)) return;
            reloadCallbacks.Remove(sender); callback?.Invoke(success != 0);
        }
        public static void ReloadData(Action<bool> callback = null) {
            if (!IsActive) { callback?.Invoke(false); return; }
            int request = nextRequest++; reloadCallbacks[request] = callback;
#if UNITY_WEBGL && !UNITY_EDITOR
            primeSDK_youtube_reloadData(request, OnReload);
#endif
        }
        public static void OpenVideo(string id) { OpenContent(id, false); }
        public static void OpenPlayable(string id) { OpenContent(id, true); }
        private static void OpenContent(string id, bool playable) {
            if (!IsActive || string.IsNullOrWhiteSpace(id)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            primeSDK_youtube_openContent(id, playable);
#endif
        }
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { UnityEngine.Application.logMessageReceived -= OnLog; initialized = false; IsPaused = false; PauseChanged = null; reloadCallbacks.Clear(); nextRequest = 0; }
    }
}
