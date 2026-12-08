using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace ViverseAdSDK
{

    public class ViverseAdsClient : MonoBehaviour
    {
        public static ViverseAdsClient Instance { get; private set; }

        public bool IsInitialized { get; private set; }

        public event Action OnInitialized;

        public event Action<string> OnInitializeFailed;

        private TaskCompletionSource<bool> _initTcs;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ViverseAdSDK_Initialize(
            string appId,
            string gameObjectName,
            string callbackMethodName,
            string sdkUrl);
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

            if (_initTcs != null && !_initTcs.Task.IsCompleted)
            {
                _initTcs.TrySetResult(false);
            }
            _initTcs = null;
            IsInitialized = false;
        }

        public Task<bool> InitAsync(string appId, string sdkUrl = "")
        {
            if (string.IsNullOrEmpty(appId))
            {
                const string msg = "[ViverseAdsClient] appId must not be null or empty.";
                Debug.LogError(msg);
                OnInitializeFailed?.Invoke(msg);
                var failTcs = new TaskCompletionSource<bool>();
                failTcs.SetResult(false);
                return failTcs.Task;
            }

            if (_initTcs != null && !_initTcs.Task.IsCompleted)
            {
                Debug.LogWarning("[ViverseAdsClient] Initialization already in progress. Returning existing task.");
                return _initTcs.Task;
            }

            _initTcs = new TaskCompletionSource<bool>();

#if UNITY_WEBGL && !UNITY_EDITOR
            ViverseAdSDK_Initialize(appId, gameObject.name, nameof(ReceiveMessageFromJS), sdkUrl);
#else

            Debug.Log("[ViverseAdsClient] Editor mock: simulating initialization success.");
            ReceiveMessageFromJS("{\"eventName\":\"" + ViverseAdEventName.InitializeSuccess + "\"}");
#endif

            return _initTcs.Task;
        }

        public void ReceiveMessageFromJS(string jsonPayload)
        {
            Debug.Log($"[ViverseAdsClient] Received from JS: {jsonPayload}");

            if (_initTcs == null)
            {
                Debug.LogWarning("[ViverseAdsClient] Received JS callback after GameObject destroyed.");
                return;
            }

            try
            {
                var payload = JsonUtility.FromJson<ViverseAdCallbackPayload>(jsonPayload);
                if (payload == null)
                {
                    HandleInitError("Received null payload from JS bridge.");
                    return;
                }

                switch (payload.eventName)
                {
                    case ViverseAdEventName.InitializeSuccess:
                        IsInitialized = true;
                        _initTcs.TrySetResult(true);
                        OnInitialized?.Invoke();
                        break;

                    case ViverseAdEventName.InitializeError:
                        HandleInitError(string.IsNullOrEmpty(payload.data)
                            ? "Unknown initialization error"
                            : payload.data);
                        break;

                    default:
                        Debug.LogWarning($"[ViverseAdsClient] Unknown event name: {payload.eventName}");
                        break;
                }
            }
            catch (Exception ex)
            {
                HandleInitError($"Failed to parse JS callback payload: {ex.Message}");
            }
        }

        private void HandleInitError(string message)
        {
            IsInitialized = false;
            Debug.LogError($"[ViverseAdsClient] Initialization failed: {message}");
            _initTcs?.TrySetResult(false);
            OnInitializeFailed?.Invoke(message);
        }
    }
}
