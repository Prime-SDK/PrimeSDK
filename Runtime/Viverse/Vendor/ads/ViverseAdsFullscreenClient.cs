using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace ViverseAdSDK
{

    public class ViverseAdsFullscreenClient : MonoBehaviour
    {
        public static ViverseAdsFullscreenClient Instance { get; private set; }

        public event Action<FullscreenAdHandle> OnReady;
        public event Action<FullscreenAdHandle> OnBreakStart;
        public event Action<FullscreenAdHandle, bool> OnBreakEnd;
        public event Action<FullscreenAdHandle, float, string> OnRewardGranted;
        public event Action<FullscreenAdHandle, string> OnError;

        private readonly Dictionary<string, TaskCompletionSource<FullscreenAdHandle>> _pendingRequests
            = new Dictionary<string, TaskCompletionSource<FullscreenAdHandle>>();

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ViverseAdSDK_ShowOverlay(
            string requestId,
            string gameObjectName,
            string callbackMethodName);

        [DllImport("__Internal")]
        private static extern void ViverseAdSDK_ShowVideo(
            string requestId,
            string gameObjectName,
            string callbackMethodName);

        [DllImport("__Internal")]
        private static extern void ViverseAdSDK_ShowRewardOverlay(
            string requestId,
            string gameObjectName,
            string callbackMethodName);

        [DllImport("__Internal")]
        private static extern void ViverseAdSDK_ShowRewardVideo(
            string requestId,
            string gameObjectName,
            string callbackMethodName);
#endif

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            foreach (var pending in _pendingRequests.Values)
            {
                if (!pending.Task.IsCompleted)
                {
                    pending.TrySetException(
                        new OperationCanceledException("[ViverseAdsFullscreenClient] Component destroyed before request completed."));
                }
            }
            _pendingRequests.Clear();
        }

        public Task<FullscreenAdHandle> ShowOverlayAsync()
        {
            return ShowInternal(FullscreenAdFormat.Overlay);
        }

        public Task<FullscreenAdHandle> ShowVideoAsync()
        {
            return ShowInternal(FullscreenAdFormat.Video);
        }

        public Task<FullscreenAdHandle> ShowRewardOverlayAsync()
        {
            return ShowInternal(FullscreenAdFormat.RewardOverlay);
        }

        public Task<FullscreenAdHandle> ShowRewardVideoAsync()
        {
            return ShowInternal(FullscreenAdFormat.RewardVideo);
        }

        private Task<FullscreenAdHandle> ShowInternal(FullscreenAdFormat format)
        {
            if (ViverseAdsClient.Instance == null || !ViverseAdsClient.Instance.IsInitialized)
            {
                const string msg = "[ViverseAdsFullscreenClient] ViverseAdsClient is not initialized. " +
                                   "Ensure ViverseAdsClient is in the scene and InitAsync has completed successfully.";
                Debug.LogError(msg);
                var fail = new TaskCompletionSource<FullscreenAdHandle>();
                fail.SetException(new InvalidOperationException(msg));
                OnError?.Invoke(new FullscreenAdHandle { RequestId = string.Empty, Format = format }, msg);
                return fail.Task;
            }

            var requestId = Guid.NewGuid().ToString("N");
            var handle = new FullscreenAdHandle
            {
                RequestId = requestId,
                Format = format,
            };

            var tcs = new TaskCompletionSource<FullscreenAdHandle>();
            _pendingRequests[requestId] = tcs;

#if UNITY_WEBGL && !UNITY_EDITOR
            switch (format)
            {
                case FullscreenAdFormat.Overlay:
                    ViverseAdSDK_ShowOverlay(requestId, gameObject.name, nameof(ReceiveFullscreenMessageFromJS));
                    break;
                case FullscreenAdFormat.Video:
                    ViverseAdSDK_ShowVideo(requestId, gameObject.name, nameof(ReceiveFullscreenMessageFromJS));
                    break;
                case FullscreenAdFormat.RewardOverlay:
                    ViverseAdSDK_ShowRewardOverlay(requestId, gameObject.name, nameof(ReceiveFullscreenMessageFromJS));
                    break;
                case FullscreenAdFormat.RewardVideo:
                    ViverseAdSDK_ShowRewardVideo(requestId, gameObject.name, nameof(ReceiveFullscreenMessageFromJS));
                    break;
                default:
                    _pendingRequests.Remove(requestId);
                    tcs.SetException(new ArgumentException("Unsupported fullscreen format", nameof(format)));
                    break;
            }
#else
            Debug.Log($"[ViverseAdsFullscreenClient] Editor mock: simulating lifecycle for {format}, id={requestId}.");
            _ = EmitMockLifecycleAsync(handle);
#endif

            return tcs.Task;
        }

        private async Task EmitMockLifecycleAsync(FullscreenAdHandle handle)
        {
            ReceiveFullscreenMessageFromJS(BuildPayload(
                ViverseAdEventName.FullscreenReady,
                handle.RequestId,
                handle.Format));
            await Task.Yield();

            ReceiveFullscreenMessageFromJS(BuildPayload(
                ViverseAdEventName.FullscreenBreakStart,
                handle.RequestId,
                handle.Format));
            await Task.Yield();

            if (handle.Format == FullscreenAdFormat.RewardOverlay ||
                handle.Format == FullscreenAdFormat.RewardVideo)
            {
                ReceiveFullscreenMessageFromJS(BuildPayload(
                    ViverseAdEventName.FullscreenRewardGranted,
                    handle.RequestId,
                    handle.Format,
                    rewardAmount: 1f,
                    rewardType: "mock"));
                await Task.Yield();
            }

            ReceiveFullscreenMessageFromJS(BuildPayload(
                ViverseAdEventName.FullscreenBreakEnd,
                handle.RequestId,
                handle.Format,
                skipped: false));
        }

        private static string BuildPayload(
            string eventName,
            string requestId,
            FullscreenAdFormat format,
            string errorMessage = null,
            bool skipped = false,
            float rewardAmount = 0f,
            string rewardType = null)
        {
            var formatValue = FullscreenAdFormatHelper.ToSdkFormat(format);

            var callbackData = new FullscreenCallbackData
            {
                requestId = requestId,
                format = formatValue,
                errorMessage = errorMessage,
                skipped = skipped,
                rewardAmount = rewardAmount,
                rewardType = rewardType
            };

            var dataJson = JsonUtility.ToJson(callbackData);
            dataJson = dataJson.Replace("\"", "\\\"");

            return "{\"eventName\":\"" + eventName + "\",\"data\":\"" + dataJson + "\"}";
        }

        public void ReceiveFullscreenMessageFromJS(string jsonPayload)
        {
            if (string.IsNullOrEmpty(jsonPayload))
            {
                Debug.LogWarning("[ViverseAdsFullscreenClient] ReceiveFullscreenMessageFromJS received null or empty payload.");
                return;
            }

            ViverseAdCallbackPayload envelope;
            try
            {
                envelope = JsonUtility.FromJson<ViverseAdCallbackPayload>(jsonPayload);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ViverseAdsFullscreenClient] Failed to parse callback envelope: {ex.Message}, raw payload: {jsonPayload}");
                return;
            }

            if (envelope == null || string.IsNullOrEmpty(envelope.eventName))
            {
                Debug.LogWarning("[ViverseAdsFullscreenClient] Received callback with missing eventName.");
                return;
            }

            FullscreenCallbackData callbackData = null;
            if (!string.IsNullOrEmpty(envelope.data))
            {
                try
                {
                    callbackData = JsonUtility.FromJson<FullscreenCallbackData>(envelope.data);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[ViverseAdsFullscreenClient] Failed to parse fullscreen callback data: {ex.Message}");
                }
            }

            var requestId = callbackData?.requestId ?? string.Empty;
            var handle = new FullscreenAdHandle
            {
                RequestId = requestId,
                Format = ParseFormat(callbackData?.format),
            };

            switch (envelope.eventName)
            {
                case ViverseAdEventName.FullscreenReady:
                    ResolvePending(handle);
                    OnReady?.Invoke(handle);
                    break;

                case ViverseAdEventName.FullscreenBreakStart:
                    ResolvePending(handle);
                    OnBreakStart?.Invoke(handle);
                    break;

                case ViverseAdEventName.FullscreenBreakEnd:
                    ResolvePending(handle);
                    _pendingRequests.Remove(requestId);
                    OnBreakEnd?.Invoke(handle, callbackData != null && callbackData.skipped);
                    break;

                case ViverseAdEventName.FullscreenRewardGranted:
                    OnRewardGranted?.Invoke(
                        handle,
                        callbackData != null ? callbackData.rewardAmount : 0f,
                        callbackData?.rewardType);
                    break;

                case ViverseAdEventName.FullscreenError:
                    var msg = callbackData?.errorMessage ?? "Unknown fullscreen error.";
                    if (_pendingRequests.TryGetValue(requestId, out var tcs))
                    {
                        _pendingRequests.Remove(requestId);
                        tcs.TrySetException(new Exception(msg));
                    }
                    OnError?.Invoke(handle, msg);
                    break;

                default:
                    Debug.LogWarning($"[ViverseAdsFullscreenClient] Unknown fullscreen eventName: {envelope.eventName}");
                    break;
            }
        }

        private void ResolvePending(FullscreenAdHandle handle)
        {
            if (_pendingRequests.TryGetValue(handle.RequestId, out var tcs) && !tcs.Task.IsCompleted)
            {
                tcs.TrySetResult(handle);
            }
        }

        private static FullscreenAdFormat ParseFormat(string value)
        {
            switch (value)
            {
                case "overlay":
                    return FullscreenAdFormat.Overlay;
                case "video":
                    return FullscreenAdFormat.Video;
                case "reward_overlay":
                    return FullscreenAdFormat.RewardOverlay;
                case "reward_video":
                    return FullscreenAdFormat.RewardVideo;
                default:
                    return FullscreenAdFormat.Overlay;
            }
        }
    }
}
