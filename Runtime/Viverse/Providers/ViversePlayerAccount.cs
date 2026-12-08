using System;
using System.Threading.Tasks;
using PrimeGames.SDK.Common;

namespace PrimeGames.SDK.Viverse {
    [UnityEngine.Scripting.Preserve]
    public sealed class ViversePlayerAccount : CommonPlayerAccount {
        private readonly ViverseContext context;
        private readonly IEventAggregator events;
        private bool signingIn;
        [UnityEngine.Scripting.Preserve]
        public ViversePlayerAccount(PreferencesReader preferences, IEventAggregator events) {
            context = ViverseContext.Get(preferences);
            this.events = events;
            Initialize();
        }
        private async void Initialize() { await context.AuthReady; SetInitialized(); }
        protected override string GetDisplayNameImpl() => context.DisplayName;
        protected override string GetFirstNameImpl() => "";
        protected override string GetLastNameImpl() => "";
        protected override string GetUsernameImpl() => context.DisplayName;
        protected override string GetUniqueIdImpl() => context.AccountId;
        protected override bool IsLoggedInImpl() => context.SessionValid;
        protected override async void InvokeLoginImpl(Action success = null, Action failure = null) {
            if (signingIn) { failure?.Invoke(); return; }
            signingIn = true;
            try {
                await context.AuthReady;
                if (context.SessionValid) { success?.Invoke(); return; }
                if (!context.Auth.IsReady) throw new InvalidOperationException("Viverse authentication is unavailable");
                await ViverseData.CheckpointAsync();
                events.Publish(this, new PauseSourceEvent("ViverseLogin", true));
                var result = new TaskCompletionSource<bool>();
                void LoggedIn(ViverseSDK.AuthResult _) { result.TrySetResult(true); }
                void Failed(string _) { result.TrySetResult(false); }
                context.Auth.OnLoginSuccess += LoggedIn;
                context.Auth.OnError += Failed;
                try {
                    context.Auth.Login();
                    bool loggedIn = await result.Task;
                    if (loggedIn) {
                        await context.AccountTransition;
                        success?.Invoke();
                    } else failure?.Invoke();
                }
                finally { context.Auth.OnLoginSuccess -= LoggedIn; context.Auth.OnError -= Failed; }
            }
            catch (Exception error) { Logger.CreateError(this, "Viverse login", error.Message); failure?.Invoke(); }
            finally { signingIn = false; events.Publish(this, new PauseSourceEvent("ViverseLogin", false)); }
        }
    }
}
