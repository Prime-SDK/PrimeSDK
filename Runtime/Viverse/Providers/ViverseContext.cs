using System;
using System.Threading.Tasks;
using PrimeGames.SDK.Common;
using UnityEngine;
using ViverseSDK;
using ViverseAdSDK;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Viverse {
    internal sealed class ViverseContext {
        private static ViverseContext instance;
        public readonly Viverse_PropertyGroup Settings;
        public readonly AuthManager Auth;
        public readonly ViverseAdsClient AdClient;
        public readonly ViverseAdsFullscreenClient Fullscreen;
        public readonly CloudSaveClient Cloud;
        public readonly Task AuthReady;
        public readonly Task<bool> AdsReady;
        public bool HasPlayed;
        public bool SessionValid { get; private set; }
        public string DisplayName { get; private set; } = "";
        public string AccountId => SessionValid ? Auth.AccountId : "";
        public string Token => SessionValid ? Auth.AccessToken : "";
        public Func<Task> AccountChanged;
        public Task AccountTransition { get; private set; } = Task.CompletedTask;
        private readonly TaskCompletionSource<bool> authCompletion = new();

        public static ViverseContext Get(PreferencesReader preferences) {
            if (instance != null) return instance;
            var settings = preferences.GetPropertyGroup<Viverse_PropertyGroup>("PrimeWebConfiguration");
            instance = new ViverseContext(settings);
            return instance;
        }

        private ViverseContext(Viverse_PropertyGroup settings) {
            Settings = settings;
            Auth = Component<AuthManager>("PrimeSDK.Viverse.Auth");
            AdClient = Component<ViverseAdsClient>("PrimeSDK.Viverse.Ads");
            Fullscreen = Component<ViverseAdsFullscreenClient>("PrimeSDK.Viverse.Fullscreen");
            Cloud = new CloudSaveClient(settings.appId);
            Auth.OnLoginSuccess += OnLogin;
            Auth.OnSessionChecked += valid => {
                SessionValid = valid && Auth.IsLoggedIn && !string.IsNullOrEmpty(Auth.AccountId);
                authCompletion.TrySetResult(SessionValid);
            };
            Auth.OnLogout += () => { SessionValid = false; DisplayName = ""; AccountTransition = ChangeAccount(); };
            Auth.OnError += error => { Logger.CreateWarning("Viverse auth", error); authCompletion.TrySetResult(false); };
            AuthReady = InitializeAuth();
            AdsReady = InitializeAds();
        }

        private static T Component<T>(string name) where T : Component {
            var existing = UnityEngine.Object.FindObjectOfType<T>();
            return existing != null ? existing : new GameObject(name).AddComponent<T>();
        }

        private async Task InitializeAuth() {
            if (string.IsNullOrWhiteSpace(Settings.appId)) { authCompletion.TrySetResult(false); return; }
            try {
                Auth.Initialize(Settings.appId.Trim());
                SessionValid = await Within(authCompletion.Task, "Viverse session");
                await ReadProfile();
            }
            catch (Exception error) {
                SessionValid = false;
                authCompletion.TrySetResult(false);
                Logger.CreateWarning("Viverse session", error.Message);
            }
        }

        private async Task<bool> InitializeAds() {
            if (string.IsNullOrWhiteSpace(Settings.appId)) return false;
            try { return await Within(AdClient.InitAsync(Settings.appId.Trim(), Settings.adsSdkUrl), "Viverse ads"); }
            catch (Exception error) { Logger.CreateWarning("Viverse ads", error.Message); return false; }
        }

        private void OnLogin(AuthResult result) {
            bool initial = !authCompletion.Task.IsCompleted;
            SessionValid = !string.IsNullOrEmpty(result.access_token) && !string.IsNullOrEmpty(result.account_id);
            if (!initial) AccountTransition = ChangeAccount();
        }

        private async Task ChangeAccount() {
            try { await ReadProfile(); if (AccountChanged != null) await AccountChanged(); }
            catch (Exception error) { Logger.CreateError("Viverse account", error.Message); throw; }
        }

        private async Task ReadProfile() {
            DisplayName = "";
            if (!SessionValid) return;
            try {
                var result = await Within(new AvatarClient().GetProfile(Token), "Viverse profile");
                if (result.success) {
                    var value = MiniJson.Deserialize(result.data) as System.Collections.Generic.Dictionary<string, object>;
                    if (value != null && value.TryGetValue("name", out var name)) DisplayName = name as string ?? "";
                }
            }
            catch (Exception error) { Logger.CreateWarning("Viverse profile", error.Message); }
        }

        public static async Task<T> Within<T>(Task<T> task, string operation) {
            if (await Task.WhenAny(task, Task.Delay(15000)) != task) throw new TimeoutException(operation);
            return await task;
        }
    }
}
