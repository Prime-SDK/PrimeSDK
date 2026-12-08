using PrimeGames.SDK.Common;

namespace PrimeGames.SDK.Viverse {
    [UnityEngine.Scripting.Preserve]
    public sealed class ViverseGameplayReporter : CommonGameplayReporter {
        private readonly ViverseContext context;
        [UnityEngine.Scripting.Preserve]
        public ViverseGameplayReporter(PreferencesReader preferences) { context = ViverseContext.Get(preferences); SetInitialized(); }
        protected override void GameIsReadyImpl() { }
        protected override void GameplayStartImpl(int level = 0) { context.HasPlayed = true; }
        protected override void GameplayRestartImpl(int level = 0) { context.HasPlayed = true; }
        protected override void GameplayStopImpl(int level = 0) { }
    }
}
